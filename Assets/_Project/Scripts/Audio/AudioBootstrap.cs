using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>
    /// Gives every new player footsteps and impact sounds, every enemy its footsteps, and every
    /// world its background, in the Labyrinth scene. Footstep sounds are prepared once per session.
    /// </summary>
    public static class AudioBootstrap
    {
        private static AudioConfig s_defaults;
        private static FootstepBank s_bank;
        private static AudioConfig s_bankConfig;
        private static Ambience s_ambience;
        private static ChaseMusic s_chaseMusic;
        private static CultistAudio s_cultistAudio;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            MenuAudio.Initialize(LoadConfig());
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
            WorldEvents.Unloaded -= OnWorldUnloaded;
            WorldEvents.Unloaded += OnWorldUnloaded;
            PlayerCharacter.Spawned -= OnPlayerSpawned;
            PlayerCharacter.Spawned += OnPlayerSpawned;
            PlayerCharacter.RemoteSpawned -= OnRemoteSpawned;
            PlayerCharacter.RemoteSpawned += OnRemoteSpawned;
            foreach (var remote in PlayerCharacter.All)
                if (!remote.IsLocal) OnRemoteSpawned(remote);
            EnemyCharacter.Spawned -= OnEnemySpawned;
            EnemyCharacter.Spawned += OnEnemySpawned;

            if (PlayerCharacter.Instance != null && PlayerCharacter.Instance.GetComponent<PlayerFootsteps>() == null)
            {
                OnPlayerSpawned(PlayerCharacter.Instance);
            }

            foreach (EnemyCharacter enemy in EnemyCharacter.All)
            {
                if (enemy.GetComponent<EnemyFootsteps>() == null)
                {
                    OnEnemySpawned(enemy);
                }
            }
        }

        /// <summary>The config from Resources, or one with no sounds while the asset does not exist.</summary>
        public static AudioConfig LoadConfig()
        {
            var config = Resources.Load<AudioConfig>(AudioConfig.ResourcePath);
            if (config != null)
            {
                return config;
            }

            if (s_defaults == null)
            {
                s_defaults = ScriptableObject.CreateInstance<AudioConfig>();
                s_defaults.name = "AudioConfig (defaults)";
                s_defaults.hideFlags = HideFlags.DontSave;
            }

            return s_defaults;
        }

        internal static FootstepBank Bank(AudioConfig config)
        {
            if (s_bank == null || s_bankConfig != config)
            {
                s_bank = new FootstepBank(config);
                s_bankConfig = config;
            }

            return s_bank;
        }

        private static void OnWorldReady(IWorld world)
        {
            if (!GameScenes.IsLabyrinthActive)
            {
                return;
            }

            if (s_ambience != null)
            {
                Object.Destroy(s_ambience.gameObject);
            }

            if (s_chaseMusic != null)
            {
                Object.Destroy(s_chaseMusic.gameObject);
            }

            if (s_cultistAudio != null)
            {
                Object.Destroy(s_cultistAudio.gameObject);
            }

            s_ambience = Ambience.Create(LoadConfig(), world);
            s_ambience.gameObject.AddComponent<RegionalAudio>();
            s_chaseMusic = ChaseMusic.Create(LoadConfig());
            s_cultistAudio = CultistAudio.Create(LoadConfig());
        }

        private static void OnWorldUnloaded()
        {
            if (s_ambience != null)
            {
                Object.Destroy(s_ambience.gameObject);
                s_ambience = null;
            }

            if (s_chaseMusic != null)
            {
                Object.Destroy(s_chaseMusic.gameObject);
                s_chaseMusic = null;
            }

            if (s_cultistAudio != null)
            {
                Object.Destroy(s_cultistAudio.gameObject);
                s_cultistAudio = null;
            }
        }

        private static void OnRemoteSpawned(PlayerCharacter player)
        {
            if (player.GetComponent<PlayerFootsteps>() != null) return;
            AudioConfig config = LoadConfig();
            player.gameObject.AddComponent<PlayerFootsteps>().Initialize(player, config, Bank(config));
            player.gameObject.AddComponent<InteractionAudio>().Initialize(player, config);
        }

        private static void OnPlayerSpawned(PlayerCharacter player)
        {
            AudioConfig config = LoadConfig();
            player.gameObject.AddComponent<PlayerFootsteps>().Initialize(player, config, Bank(config));
            player.gameObject.AddComponent<CombatAudio>().Initialize(config);
            player.gameObject.AddComponent<InteractionAudio>().Initialize(player, config);
        }

        private static void OnEnemySpawned(EnemyCharacter enemy)
        {
            AudioConfig config = LoadConfig();
            enemy.gameObject.AddComponent<EnemyFootsteps>().Initialize(enemy, config, Bank(config));
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_defaults = null;
            s_bank = null;
            s_bankConfig = null;
            s_ambience = null;
            s_chaseMusic = null;
            s_cultistAudio = null;
        }
    }
}
