using System;
using LabyrinthOfEndless.Enemies;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>
    /// An enemy's footsteps in 3D, one per stride as it actually moves: slow and soft when it
    /// wanders, quick and heavy when it runs, so the player hears it coming round the corner.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyFootsteps : MonoBehaviour
    {
        private const float WalkStride = 0.65f;
        private const float RunStride = 1.35f;
        private const float WalkSpeed = 1f;
        private const float RunSpeed = 4.5f;
        private const float MinSpeed = 0.3f;
        private const float TeleportDistance = 2f;
        private const float QuietestStep = 0.72f;
        private const float PitchJitter = 0.07f;

        private EnemyCharacter _enemy;
        private AudioConfig _config;
        private FootstepBank _bank;
        private AudioSource _source;
        private Vector3 _lastPosition;
        private float _travelled;

        /// <summary>Raised at every footstep with the surface it fell on.</summary>
        public event Action<GroundSurface> Stepped;

        public int StepCount { get; private set; }

        public void Initialize(EnemyCharacter enemy, AudioConfig config, FootstepBank bank)
        {
            _enemy = enemy;
            _config = config;
            _bank = bank;
            _lastPosition = transform.position;

            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 1f;
            _source.rolloffMode = AudioRolloffMode.Linear;
            _source.minDistance = 1.5f;
            _source.maxDistance = config.EnemyStepDistance;
            _source.dopplerLevel = 0f;
        }

        public static float Gain(AudioConfig config, GroundSurface surface, float run) =>
            config.EnemyStepVolume * Mathf.Max(.56f, config.StepVolume(surface)) * Mathf.Lerp(QuietestStep, 1f, run);

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (_enemy == null || deltaTime <= 0f)
            {
                return;
            }

            if (_enemy.IsDead)
            {
                enabled = false;
                return;
            }

            Vector3 position = transform.position;
            Vector3 moved = position - _lastPosition;
            moved.y = 0f;
            _lastPosition = position;
            float distance = moved.magnitude;
            float speed = distance / deltaTime;
            if (distance > TeleportDistance || speed < MinSpeed)
            {
                return;
            }

            float run = Mathf.InverseLerp(WalkSpeed, RunSpeed, speed);
            _travelled += distance;
            float stride = Mathf.Lerp(WalkStride, RunStride, run);
            if (_travelled < stride)
            {
                return;
            }

            _travelled -= stride;
            GroundSurface surface = GroundSurfaces.Probe(position);
            AudioClip clip = _bank.Pick(surface);
            if (clip != null)
            {
                _source.pitch = 1f + UnityEngine.Random.Range(-PitchJitter, PitchJitter);
                _source.volume = RegionalClips.WallGain(position);
                _source.PlayOneShot(clip, Gain(_config, surface, run));
            }

            StepCount++;
            Stepped?.Invoke(surface);
        }
    }
}
