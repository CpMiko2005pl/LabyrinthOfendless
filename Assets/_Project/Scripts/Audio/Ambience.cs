using System.Collections;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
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
        private const float SprintChamberDistance = 24f;

        private AudioConfig _config;
        private LandAmbience _land;
        private readonly RavenMix _ravens = new RavenMix();
        private CrossfadeLoop _wind;
        private CrossfadeLoop _nightInsects;
        private AudioReverbZone _reverb;
        private System.Random _random;
        private float _nextWildlifeTime;
        private float _flockReadyTime;
        private Vector3 _pendingFlockPosition;
        private Coroutine _distantFlock;
        private AudioSource _rumble;
        private bool _inChamber;
        private bool _sprintingNearChamber;

        /// <summary>Sky openness around the listener, smoothed: 0 deep in a corridor, 1 in the open.</summary>
        public float Openness { get; private set; } = 0.3f;

        public bool InChamber => _inChamber;

        public CrossfadeLoop Wind => _wind;

        public AudioReverbZone Reverb => _reverb;

        public static Ambience Create(AudioConfig config, IWorld world)
        {
            var root = new GameObject(ObjectName);
            var ambience = root.AddComponent<Ambience>();
            ambience.Initialize(config, world.Seed, world.Land, world.BeaconDirection);
            return ambience;
        }

        private void Initialize(AudioConfig config, int seed, LandKind land, Vector3 beaconDirection)
        {
            _config = config;
            _random = new System.Random(seed);

            _land = gameObject.AddComponent<LandAmbience>();
            _land.Initialize(config, seed, land);

            DreadAudio dreadAudio = gameObject.AddComponent<DreadAudio>();
            dreadAudio.Initialize(config, seed);

            DuskBellAudio duskBell = gameObject.AddComponent<DuskBellAudio>();
            duskBell.Initialize(config, beaconDirection);

            HunterSignalAudio hunterSignals = gameObject.AddComponent<HunterSignalAudio>();
            hunterSignals.Initialize(config);

            _wind = CreateLoop("WindLoop");
            _wind.Volume = config.WindCorridorVolume * _land.WindGain;
            if (config.WindLoop != null)
            {
                _wind.Play(config.WindLoop, config.WindCrossfade, (float)_random.NextDouble() * config.WindLoop.length);
            }

            _nightInsects = CreateLoop("NightInsectsLoop");
            _nightInsects.Volume = 0f;
            if (config.NightInsectsLoop != null)
            {
                _nightInsects.Play(config.NightInsectsLoop, config.NightInsectsCrossfade, (float)_random.NextDouble() * config.NightInsectsLoop.length);
            }

            _reverb = gameObject.AddComponent<AudioReverbZone>();
            _reverb.minDistance = ReverbRadius;
            _reverb.maxDistance = ReverbRadius * 2f;
            _reverb.reverbPreset = config.CorridorReverb;

            _nextWildlifeTime = Time.time + NextWildlifeDelay();
            Noise.Emitted += OnNoise;
            _rumble = gameObject.AddComponent<AudioSource>();
            _rumble.playOnAwake = false;
            _rumble.spatialBlend = 0f;
            _rumble.pitch = 0.62f;
            _rumble.clip = config.ShiftRumble;
            WorldEvents.ShiftComing += OnShiftComing;
            Ravens.FlockTookOff += OnFlockTookOff;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        private CrossfadeLoop CreateLoop(string objectName)
        {
            var loopObject = new GameObject(objectName);
            loopObject.transform.SetParent(transform, false);
            return loopObject.AddComponent<CrossfadeLoop>();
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
            if (_rumble.isPlaying)
                _rumble.volume = Mathf.Lerp(0.055f, 0.35f, WorldTremor.Strength);
            float darkness = Mathf.Clamp01(Atmosphere.Darkness);
            // Ono's dread: insects and birds fall silent, the wind drops to a dead calm.
            float wildlife = Dread.WildlifeVolume(Dread.Value);
            _wind.Volume = Mathf.Lerp(_config.WindCorridorVolume, _config.WindChamberVolume, Openness)
                * Mathf.Lerp(1f, 0.58f, darkness) * Mathf.Lerp(1f, wildlife, 0.6f);
            _nightInsects.Volume = _config.NightInsectsVolume * darkness * Mathf.Lerp(0.4f, 1f, Openness) * wildlife;
            float outdoor = AmbienceMix.Gain * _land.OutdoorGain;
            _wind.Volume *= AmbienceMix.Gain * _land.WindGain;
            _nightInsects.Volume *= outdoor;

            Vector2 thresholds = _config.ChamberOpenness;
            if (_inChamber ? Openness < thresholds.x : Openness > thresholds.y)
            {
                _inChamber = !_inChamber;
                _reverb.reverbPreset = _inChamber ? _config.ChamberReverb : _config.CorridorReverb;
            }

            bool nearChamberWhileSprinting = IsNearChamberWhileSprinting(position);
            if (nearChamberWhileSprinting && !_sprintingNearChamber)
            {
                BeginFlock(position);
            }

            _sprintingNearChamber = nearChamberWhileSprinting;

            if (Time.time >= _nextWildlifeTime)
            {
                _nextWildlifeTime = Time.time + NextWildlifeDelay();
                if (!_land.AllowsBirdCalls || Dread.Value > 0.15f || AnomalyPresence.Inside)
                {
                    // Let existing calls finish during the fade.
                }
                else if (IsNight())
                {
                    PlayFromAbove(_config.NightBirdCalls, position, RandomRange(_config.MinNightBirdDistance, _config.MaxNightBirdDistance), _config.CrowVolume);
                }
                else
                {
                    PlayFromAbove(_config.CrowCalls, position, RandomRange(_config.MinCrowDistance, _config.MaxCrowDistance), _config.CrowVolume);
                }
            }
        }

        private void OnNoise(NoiseEvent noise)
        {
            if (noise.Radius < _config.FlockTriggerRadius || Time.time < _flockReadyTime || _config.CrowFlock == null)
            {
                return;
            }

            BeginFlock(noise.Position);
        }

        // ShiftBridge handles the moving stone scrapes. Under them, a low distant roll.
        private void OnShiftComing(float seconds)
        {
            if (_rumble.clip == null || seconds <= 0f) return;
            _rumble.volume = 0f;
            _rumble.Play();
        }

        private void OnFlockTookOff(Vector3 perch, bool abovePlayer)
        {
            // RavenField owns the physical flock. Cancel even a pending noise-triggered fallback.
            if (_distantFlock != null) StopCoroutine(_distantFlock);
            _distantFlock = null;
            _flockReadyTime = Time.time + _config.FlockCooldown;
        }

        private void BeginFlock(Vector3 position)
        {
            if (!_land.AllowsBirdCalls || Time.time < _flockReadyTime || _config.CrowFlock == null)
            {
                return;
            }

            _flockReadyTime = Time.time + _config.FlockCooldown;
            _pendingFlockPosition = position;
            _distantFlock = StartCoroutine(FlockAfter(RandomRange(FlockMinDelay, FlockMaxDelay)));
        }

        private IEnumerator FlockAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            _distantFlock = null;
            if (!_land.AllowsBirdCalls || AnomalyPresence.Inside || Dread.Value > 0.15f) yield break;
            PlayFromAbove(_config.CrowFlock, _pendingFlockPosition, FlockDistance, _config.FlockVolume);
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
            OneShotAudio.PlayAt(clip, point, volume * AmbienceMix.Gain * _land.OutdoorGain, RandomRange(0.92f, 1.08f), CrowMaxAudible, CrowMinDistance);
        }

        private void PlayFromAbove(AudioClip clip, Vector3 around, float distance, float volume)
        {
            if (clip == null)
            {
                return;
            }

            float angle = RandomRange(0f, Mathf.PI * 2f);
            Vector3 point = new Vector3(around.x + Mathf.Cos(angle) * distance, CrowHeight, around.z + Mathf.Sin(angle) * distance);
            OneShotAudio.PlayAt(clip, point, volume * AmbienceMix.Gain * _land.OutdoorGain, RandomRange(0.92f, 1.08f), CrowMaxAudible, CrowMinDistance);
        }

        private bool IsNearChamberWhileSprinting(Vector3 position)
        {
            PlayerCharacter player = PlayerCharacter.Instance;
            if (player == null || player.Motor == null || !player.Motor.IsSprinting)
            {
                return false;
            }

            RegionData region = MazeWorld.Instance != null ? MazeWorld.Instance.Region : null;
            if (region == null)
            {
                return false;
            }

            for (int i = 0; i < region.Chambers.Count; i++)
            {
                Chamber chamber = region.Chambers[i];
                Vector3 minimum = region.RegionToWorld(chamber.WorldMin);
                Vector3 maximum = region.RegionToWorld(chamber.WorldMax);
                Vector3 closest = new Vector3(
                    Mathf.Clamp(position.x, minimum.x, maximum.x),
                    position.y,
                    Mathf.Clamp(position.z, minimum.z, maximum.z));
                if ((position - closest).sqrMagnitude <= SprintChamberDistance * SprintChamberDistance)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsNight()
        {
            float time = Atmosphere.TimeOfDay;
            return Atmosphere.Darkness >= 0.55f || time < 0.22f || time > 0.78f;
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

        private float NextWildlifeDelay()
        {
            return IsNight()
                ? RandomRange(_config.MinNightBirdInterval, _config.MaxNightBirdInterval)
                : RandomRange(_config.MinCrowInterval, _config.MaxCrowInterval);
        }

        private float RandomRange(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        private void OnOriginShifted(Vector3 offset)
        {
            _pendingFlockPosition += offset;
        }

        private void LateUpdate()
        {
            if (_land != null) _ravens.Apply(_land.OutdoorGain);
        }

        private void OnDestroy()
        {
            _ravens.Apply(1f);
            Noise.Emitted -= OnNoise;
            WorldEvents.ShiftComing -= OnShiftComing;
            Ravens.FlockTookOff -= OnFlockTookOff;
            WorldEvents.OriginShifted -= OnOriginShifted;
        }
    }
}
