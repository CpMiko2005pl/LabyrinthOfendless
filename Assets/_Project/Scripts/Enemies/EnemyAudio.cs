using System.Collections;
using LabyrinthOfEndless.Combat;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>The enemy's sounds from its config: a grunt when hurt, the body hitting the ground, fists landing on the player.</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAudio : MonoBehaviour
    {
        private const float VoiceHeight = 1.5f;
        private const float MinDistance = 1.5f;
        private const float MinVoiceGap = 0.35f;
        private const float PitchJitter = 0.06f;

        private EnemyConfig _config;
        private EnemyBodyVariant _body;
        private Health _health;
        private EnemyBrain _brain;
        private float _nextVoiceTime;

        public AudioSource Source { get; private set; }

        public void Initialize(EnemyCharacter enemy)
        {
            _config = enemy.Config;
            _body = enemy.Body;
            _health = enemy.Health;
            _brain = enemy.Brain;

            var voice = new GameObject("Voice") { layer = gameObject.layer };
            voice.transform.SetParent(transform, false);
            voice.transform.localPosition = new Vector3(0f, VoiceHeight, 0f);
            Source = voice.AddComponent<AudioSource>();
            Source.playOnAwake = false;
            Source.spatialBlend = 1f;
            Source.rolloffMode = AudioRolloffMode.Linear;
            Source.minDistance = MinDistance;
            Source.maxDistance = _config.AudioMaxDistance;
            Source.dopplerLevel = 0f;

            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
            _brain.PlayerHit += OnPlayerHit;
        }

        private void OnDamaged(DamageInfo damage)
        {
            // The lethal hit is voiced by the fall instead.
            if (_health.Current <= 0f || _body == null || Time.time < _nextVoiceTime)
            {
                return;
            }

            _nextVoiceTime = Time.time + MinVoiceGap;
            PlayRandom(_body.PainClips, _config.VoiceVolume, _body.VoicePitch);
        }

        private void OnDied(DamageInfo damage)
        {
            StartCoroutine(PlayAfter(_config.DeathSoundDelay, _config.DeathClips, _config.ImpactVolume));
        }

        private void OnPlayerHit(DamageInfo damage)
        {
            PlayRandom(_config.PunchHitClips, _config.ImpactVolume, 1f);
        }

        private IEnumerator PlayAfter(float delay, AudioClip[] clips, float volume)
        {
            yield return new WaitForSeconds(delay);
            PlayRandom(clips, volume, 1f);
        }

        private void PlayRandom(AudioClip[] clips, float volume, float pitch)
        {
            if (clips == null || clips.Length == 0 || Source == null)
            {
                return;
            }

            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
            {
                Source.pitch = pitch + Random.Range(-PitchJitter, PitchJitter);
                Source.PlayOneShot(clip, volume);
            }
        }

        private void OnDestroy()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Died -= OnDied;
            }

            if (_brain != null)
            {
                _brain.PlayerHit -= OnPlayerHit;
            }
        }
    }
}
