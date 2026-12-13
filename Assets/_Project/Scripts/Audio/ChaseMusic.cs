using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>Brings in two synchronized drum layers while an enemy is focused on the player.</summary>
    [DisallowMultipleComponent]
    public sealed class ChaseMusic : MonoBehaviour
    {
        private CrossfadeLoop _foundation;
        private CrossfadeLoop _accent;
        private AudioConfig _config;
        private float _intensity;

        public static float CurrentIntensity { get; private set; }

        public float Intensity => _intensity;

        public static float AmbienceGain(float intensity)
        {
            return AmbienceMix.GainForChase(intensity);
        }

        public static ChaseMusic Create(AudioConfig config)
        {
            var root = new GameObject("ChaseMusic");
            var music = root.AddComponent<ChaseMusic>();
            music.Initialize(config);
            return music;
        }

        public static float IntensityFor(EnemyState state, bool playerFocused, bool playerVisible, float timeSinceTargetSeen)
        {
            if (!playerFocused)
            {
                return 0f;
            }

            switch (state)
            {
                case EnemyState.Chase:
                    return playerVisible ? 1f : 0.72f;
                case EnemyState.Attack:
                    return 1f;
                case EnemyState.Stagger:
                    return 0.7f;
                case EnemyState.Search:
                    return 0.45f * Mathf.Clamp01(1f - Mathf.Max(0f, timeSinceTargetSeen) / 18f);
                default:
                    return 0f;
            }
        }

        private void Initialize(AudioConfig config)
        {
            _config = config;
            CurrentIntensity = 0f;
            AmbienceMix.SetChaseIntensity(0f);

            if (config.ChaseDrumLoop != null)
            {
                _foundation = CreateLoop("FoundationDrums");
                _foundation.Play(config.ChaseDrumLoop, config.ChaseDrumCrossfade, 0f);
                _foundation.Volume = 0f;
            }

            if (config.ChaseDrumAccentLoop != null)
            {
                _accent = CreateLoop("AccentDrums");
                _accent.Play(config.ChaseDrumAccentLoop, config.ChaseDrumCrossfade, 0f);
                _accent.Volume = 0f;
            }
        }

        private CrossfadeLoop CreateLoop(string objectName)
        {
            var loopObject = new GameObject(objectName);
            loopObject.transform.SetParent(transform, false);
            return loopObject.AddComponent<CrossfadeLoop>();
        }

        private void Update()
        {
            float target = 0f;
            for (int i = 0; i < EnemyCharacter.All.Count; i++)
            {
                EnemyCharacter enemy = EnemyCharacter.All[i];
                if (enemy == null || enemy.Brain == null || enemy.IsDead)
                {
                    continue;
                }

                EnemyStateMachine machine = enemy.Brain.Machine;
                target = Mathf.Max(target, IntensityFor(enemy.Brain.State, enemy.Brain.IsPlayerFocused,
                    enemy.Brain.IsSeeingPlayer, machine.TimeSinceTargetSeen));
                if (target >= 1f)
                {
                    break;
                }
            }

            float rate = target > _intensity ? _config.ChaseMusicRiseRate : _config.ChaseMusicFallRate;
            _intensity = Mathf.MoveTowards(_intensity, target, rate * Time.deltaTime);
            CurrentIntensity = _intensity;
            AmbienceMix.SetChaseIntensity(_foundation != null || _accent != null ? _intensity : 0f);

            if (_foundation != null)
            {
                _foundation.Volume = _intensity * _config.ChaseDrumVolume;
            }

            if (_accent != null)
            {
                float accentIntensity = Mathf.InverseLerp(0.35f, 0.95f, _intensity);
                _accent.Volume = accentIntensity * _config.ChaseDrumAccentVolume;
            }
        }

        private void OnDestroy()
        {
            CurrentIntensity = 0f;
            AmbienceMix.SetChaseIntensity(0f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => CurrentIntensity = 0f;
    }
}
