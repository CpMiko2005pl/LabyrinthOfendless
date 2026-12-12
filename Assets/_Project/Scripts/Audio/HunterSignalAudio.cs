using System.Collections.Generic;
using LabyrinthOfEndless.Enemies;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    [DisallowMultipleComponent]
    public sealed class HunterSignalAudio : MonoBehaviour
    {
        private const float VoiceHeight = 1.5f;
        private const float MinDistance = 3f;
        private const float WhistleCooldown = 3f;
        private const float HornCooldown = 8f;

        private AudioConfig _config;
        private readonly Dictionary<int, float> _nextWhistleTimes = new Dictionary<int, float>();
        private readonly Dictionary<int, float> _nextHornTimes = new Dictionary<int, float>();

        public void Initialize(AudioConfig config)
        {
            _config = config;
            EnemyEvents.HunterSpotted += OnHunterSpotted;
            EnemyEvents.HunterCalledAlly += OnHunterCalledAlly;
        }

        private void OnHunterSpotted(int hunterId, Vector3 position)
        {
            if (!Ready(_nextWhistleTimes, hunterId, WhistleCooldown))
            {
                return;
            }

            Play(_config.HunterWhistle, position, _config.HunterWhistleVolume, _config.HunterWhistleDistance);
        }

        private void OnHunterCalledAlly(int pairId, Vector3 position)
        {
            if (!Ready(_nextHornTimes, pairId, HornCooldown))
            {
                return;
            }

            Play(_config.HunterHorn, position, _config.HunterHornVolume, _config.HunterHornDistance);
        }

        private bool Ready(Dictionary<int, float> cooldowns, int id, float cooldown)
        {
            if (cooldowns.TryGetValue(id, out float nextTime) && Time.time < nextTime)
            {
                return false;
            }

            cooldowns[id] = Time.time + cooldown;
            return true;
        }

        private void Play(AudioClip clip, Vector3 position, float volume, float distance)
        {
            if (clip == null)
            {
                return;
            }

            OneShotAudio.PlayAt(clip, position + Vector3.up * VoiceHeight, volume, 1f, distance, MinDistance);
        }

        private void OnDestroy()
        {
            EnemyEvents.HunterSpotted -= OnHunterSpotted;
            EnemyEvents.HunterCalledAlly -= OnHunterCalledAlly;
        }
    }
}
