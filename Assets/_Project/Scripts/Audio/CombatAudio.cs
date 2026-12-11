using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>
    /// The sounds around the pistol that it does not make itself: where the bullet lands (dirt,
    /// stone with the odd ricochet, or flesh) and the slide snapping forward after a reload from empty.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatAudio : MonoBehaviour
    {
        private const float MaxImpactSeconds = 1.2f;
        private const float SurfaceOffset = 0.05f;
        private const float FleshPitch = 0.75f;
        private const float PitchJitter = 0.08f;

        private AudioConfig _config;
        private PistolController _pistol;
        private AudioSource _source;
        private AudioClip[] _ground;
        private AudioClip[] _stone;
        private AudioClip[] _ricochets;
        private AudioClip[] _flesh;
        private AudioClip _slideRelease;

        public void Initialize(AudioConfig config)
        {
            _config = config;
            _ground = PreparedClips.Prepare(config.GroundImpacts, true, MaxImpactSeconds);
            _stone = PreparedClips.Prepare(config.StoneImpacts, true, MaxImpactSeconds);
            _ricochets = PreparedClips.Prepare(config.Ricochets, true, MaxImpactSeconds);
            _flesh = PreparedClips.Prepare(config.FleshImpacts, true, MaxImpactSeconds);
            _slideRelease = PreparedClips.Segment(config.SlideRackClip, config.SlideReleaseStart, config.SlideReleaseLength);

            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
        }

        // The pistol is equipped by another listener of the same spawn event, so it is looked up a frame later.
        private void Start()
        {
            _pistol = GetComponent<PistolController>();
            if (_pistol != null)
            {
                _pistol.Fired += OnFired;
                _pistol.SlideReleased += OnSlideReleased;
            }
        }

        private void OnFired(ShotResult shot)
        {
            if (!shot.HitSomething)
            {
                return;
            }

            Vector3 point = shot.Point + shot.Normal * SurfaceOffset;
            if (shot.HitDamageable)
            {
                Play(_flesh, point, FleshPitch);
            }
            else if (shot.Collider != null && shot.Collider.gameObject.layer == GameLayers.Ground)
            {
                Play(_ground, point, 1f);
            }
            else
            {
                Play(_stone, point, 1f);
                if (Random.value < _config.RicochetChance)
                {
                    Play(_ricochets, point, 1f);
                }
            }
        }

        private void OnSlideReleased()
        {
            if (_slideRelease != null)
            {
                _source.PlayOneShot(_slideRelease, _config.SlideVolume);
            }
        }

        private void Play(AudioClip[] clips, Vector3 point, float pitch)
        {
            if (clips.Length > 0)
            {
                OneShotAudio.PlayAt(clips[Random.Range(0, clips.Length)], point, _config.ImpactVolume, pitch + Random.Range(-PitchJitter, PitchJitter), _config.ImpactDistance);
            }
        }

        private void OnDestroy()
        {
            if (_pistol != null)
            {
                _pistol.Fired -= OnFired;
                _pistol.SlideReleased -= OnSlideReleased;
            }
        }
    }
}
