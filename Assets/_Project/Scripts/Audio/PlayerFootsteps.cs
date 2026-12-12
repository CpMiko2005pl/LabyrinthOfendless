using System;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>The player's own footsteps, by surface and gait, and the thud of a hard landing. Heard in 2D.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerFootsteps : MonoBehaviour
    {
        private const float ProbeHeight = 0.3f;
        private const float ProbeLength = 0.8f;
        private const float PitchJitter = 0.06f;
        private const float SoftLandingSpeed = 3f;
        private const float HardLandingSpeed = 9f;

        private PlayerCharacter _player;
        private AudioConfig _config;
        private FootstepBank _bank;
        private AudioSource _source;

        /// <summary>Raised at every footstep with the surface it fell on.</summary>
        public event Action<GroundSurface> Stepped;

        public GroundSurface LastSurface { get; private set; }

        public void Initialize(PlayerCharacter player, AudioConfig config, FootstepBank bank)
        {
            _player = player;
            _config = config;
            _bank = bank;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;

            _player.Motor.Footstep += OnFootstep;
            _player.Motor.Landed += OnLanded;
        }

        private void OnFootstep()
        {
            if (_player.Death.IsDead)
            {
                return;
            }

            FirstPersonMotor motor = _player.Motor;
            float gait = motor.IsCrouching ? _config.CrouchVolume : motor.IsSprinting ? _config.SprintVolume : _config.WalkVolume;
            Step(gait);
            Noise.Emit(transform.position, NoiseRadius(LastSurface, motor.IsCrouching, motor.IsSprinting), gameObject);
        }

        public static float NoiseRadius(GroundSurface surface, bool isCrouching, bool isSprinting)
        {
            if (surface == GroundSurface.Water)
            {
                return isCrouching ? 6f : isSprinting ? 24f : 14f;
            }

            switch (surface)
            {
                case GroundSurface.Gravel:
                    return isCrouching ? 2f : isSprinting ? 18f : 8f;
                case GroundSurface.Grass:
                    return isCrouching ? 1f : isSprinting ? 10f : 4f;
                case GroundSurface.Leaves:
                    return isCrouching ? 7f : isSprinting ? 32f : 18f;
                case GroundSurface.Mud:
                    return isCrouching ? 2f : isSprinting ? 15f : 7f;
                case GroundSurface.Ash:
                    return isCrouching ? 1f : isSprinting ? 6f : 3f;
                default:
                    return isCrouching ? 1.5f : isSprinting ? 12f : 5f;
            }
        }

        private void OnLanded(float fallSpeed)
        {
            float hardness = Mathf.InverseLerp(SoftLandingSpeed, HardLandingSpeed, fallSpeed);
            if (hardness <= 0f || _config.LandingClips.Length == 0)
            {
                return;
            }

            AudioClip thud = _config.LandingClips[UnityEngine.Random.Range(0, _config.LandingClips.Length)];
            _source.pitch = 1f;
            _source.PlayOneShot(thud, _config.LandingVolume * hardness);
        }

        private void Step(float volume)
        {
            LastSurface = Probe();
            AudioClip clip = _bank.Pick(LastSurface);
            if (clip != null)
            {
                _source.pitch = 1f + UnityEngine.Random.Range(-PitchJitter, PitchJitter);
                _source.PlayOneShot(clip, volume * _bank.Volume(LastSurface));
            }

            Stepped?.Invoke(LastSurface);
        }

        private GroundSurface Probe()
        {
            Vector3 feet = transform.position;
            if (Physics.Raycast(feet + Vector3.up * ProbeHeight, Vector3.down, out RaycastHit hit, ProbeLength, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                return GroundSurfaces.At(hit.point, hit.collider);
            }

            return GroundSurfaces.At(feet, null);
        }

        private void OnDestroy()
        {
            if (_player != null && _player.Motor != null)
            {
                _player.Motor.Footstep -= OnFootstep;
                _player.Motor.Landed -= OnLanded;
            }
        }
    }
}
