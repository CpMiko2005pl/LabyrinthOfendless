using System.Collections;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>
    /// The background of the labyrinth (DESIGN.md 8): wind over the walls, louder where more sky is
    /// open, crows calling from somewhere above, a flock taking off after a shot, and a reverb that
    /// follows the listener: a narrow stone alley in the corridors, an open quarry in the chambers.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Ambience : MonoBehaviour
    {
        public const string ObjectName = "Ambience";

        private const float OpennessSmoothing = 0.6f;
        private const float CrowHeight = 14f;
        private const float CrowMinDistance = 10f;
        private const float CrowMaxAudible = 140f;
        private const float FlockMinDelay = 0.3f;
        private const float FlockMaxDelay = 0.9f;
        private const float FlockDistance = 35f;
        private const float ReverbRadius = 30f;

        private AudioConfig _config;
        private CrossfadeLoop _wind;
        private AudioReverbZone _reverb;
        private System.Random _random;
        private float _nextCrowTime;
        private float _flockReadyTime;
        private bool _inChamber;

        /// <summary>Sky openness around the listener, smoothed: 0 deep in a corridor, 1 in the open.</summary>
        public float Openness { get; private set; } = 0.3f;

        public bool InChamber => _inChamber;

        public CrossfadeLoop Wind => _wind;

        public AudioReverbZone Reverb => _reverb;

        public static Ambience Create(AudioConfig config, int seed)
        {
            var root = new GameObject(ObjectName);
            var ambience = root.AddComponent<Ambience>();
            ambience.Initialize(config, seed);
            return ambience;
        }

        private void Initialize(AudioConfig config, int seed)
        {
            _config = config;
            _random = new System.Random(seed);

            _wind = gameObject.AddComponent<CrossfadeLoop>();
            _wind.Volume = config.WindCorridorVolume;
            if (config.WindLoop != null)
            {
                _wind.Play(config.WindLoop, config.WindCrossfade, (float)_random.NextDouble() * config.WindLoop.length);
            }

            _reverb = gameObject.AddComponent<AudioReverbZone>();
            _reverb.minDistance = ReverbRadius;
            _reverb.maxDistance = ReverbRadius * 2f;
            _reverb.reverbPreset = config.CorridorReverb;

            _nextCrowTime = Time.time + NextCrowDelay();
            Noise.Emitted += OnNoise;
        }

        private void Update()
        {
            Camera listener = Camera.main;
            if (listener == null)
            {
                return;
            }

            Vector3 position = listener.transform.position;
            transform.position = position;

            Openness = Mathf.MoveTowards(Openness, SampleOpenness(position), OpennessSmoothing * Time.deltaTime);
            _wind.Volume = Mathf.Lerp(_config.WindCorridorVolume, _config.WindChamberVolume, Openness);

            Vector2 thresholds = _config.ChamberOpenness;
            if (_inChamber ? Openness < thresholds.x : Openness > thresholds.y)
            {
                _inChamber = !_inChamber;
                _reverb.reverbPreset = _inChamber ? _config.ChamberReverb : _config.CorridorReverb;
            }

            if (Time.time >= _nextCrowTime)
            {
                _nextCrowTime = Time.time + NextCrowDelay();
                PlayFromAbove(_config.CrowCalls, position, RandomRange(_config.MinCrowDistance, _config.MaxCrowDistance), _config.CrowVolume);
            }
        }

        private void OnNoise(NoiseEvent noise)
        {
            if (noise.Radius < _config.FlockTriggerRadius || Time.time < _flockReadyTime || _config.CrowFlock == null)
            {
                return;
            }

            _flockReadyTime = Time.time + _config.FlockCooldown;
            StartCoroutine(FlockAfter(RandomRange(FlockMinDelay, FlockMaxDelay), noise.Position));
        }

        private IEnumerator FlockAfter(float delay, Vector3 near)
        {
            yield return new WaitForSeconds(delay);
            PlayFromAbove(new[] { _config.CrowFlock }, near, FlockDistance, _config.FlockVolume);
        }

        private void PlayFromAbove(AudioClip[] clips, Vector3 around, float distance, float volume)
        {
            if (clips == null || clips.Length == 0)
            {
                return;
            }

            float angle = RandomRange(0f, Mathf.PI * 2f);
            Vector3 point = new Vector3(around.x + Mathf.Cos(angle) * distance, CrowHeight, around.z + Mathf.Sin(angle) * distance);
            AudioClip clip = clips[_random.Next(clips.Length)];
            OneShotAudio.PlayAt(clip, point, volume, RandomRange(0.92f, 1.08f), CrowMaxAudible, CrowMinDistance);
        }

        private static float SampleOpenness(Vector3 position)
        {
            MazeWorld world = MazeWorld.Instance;
            RegionData region = world != null ? world.Region : null;
            if (region == null)
            {
                return 1f;
            }

            Vector2Int tile = region.WorldToTile(position);
            return region.GetSkyOpenness(tile.x, tile.y);
        }

        private float NextCrowDelay() => RandomRange(_config.MinCrowInterval, _config.MaxCrowInterval);

        private float RandomRange(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        private void OnDestroy()
        {
            Noise.Emitted -= OnNoise;
        }
    }
}
