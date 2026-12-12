using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Places enemies on the world's spawn points whenever a world becomes ready in the Labyrinth
    /// scene, spread from the nearest point to the farthest, and removes them when it is torn down.
    /// </summary>
    public static class EnemyBootstrap
    {
        private static EnemyConfig s_defaults;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
            WorldEvents.Unloaded -= OnWorldUnloaded;
            WorldEvents.Unloaded += OnWorldUnloaded;
            WorldEvents.OriginShifted -= OnOriginShifted;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        // The world re-centres itself on the player's region; every enemy moves with it.
        private static void OnOriginShifted(Vector3 offset)
        {
            foreach (EnemyCharacter enemy in EnemyCharacter.All)
            {
                if (enemy != null && enemy.Brain != null)
                {
                    enemy.Brain.Shift(offset);
                }
            }
        }

        /// <summary>The config from Resources, or one with the defaults while the asset does not exist.</summary>
        public static EnemyConfig LoadConfig()
        {
            var config = Resources.Load<EnemyConfig>(EnemyConfig.ResourcePath);
            if (config != null)
            {
                return config;
            }

            if (s_defaults == null)
            {
                s_defaults = ScriptableObject.CreateInstance<EnemyConfig>();
                s_defaults.name = "EnemyConfig (defaults)";
                s_defaults.hideFlags = HideFlags.DontSave;
            }

            return s_defaults;
        }

        /// <summary>
        /// Indices of <paramref name="count"/> spawn points out of <paramref name="available"/>, spread
        /// evenly from the first (nearest) to the last (farthest).
        /// </summary>
        public static List<int> SpreadIndices(int count, int available)
        {
            var indices = new List<int>();
            count = Mathf.Min(count, available);
            for (int i = 0; i < count; i++)
            {
                indices.Add(count == 1 ? 0 : Mathf.RoundToInt(i * (available - 1f) / (count - 1f)));
            }

            return indices;
        }

        private static void OnWorldReady(IWorld world)
        {
            if (!GameScenes.IsLabyrinthActive)
            {
                return;
            }

            DespawnAll();
            EnemyConfig config = LoadConfig();
            IReadOnlyList<Vector3> points = world.EnemySpawnPoints;
            var random = new System.Random(world.Seed);
            List<int> indices = SpreadIndices(config.Count, points.Count);
            foreach (int index in indices)
            {
                Quaternion facing = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                EnemyCharacter.Spawn(config, points[index], facing, random.Next());
            }

            Debug.Log($"[Enemies] Placed {indices.Count} of {config.Count} on {points.Count} spawn points.");
        }

        private static void OnWorldUnloaded()
        {
            DespawnAll();
        }

        private static void DespawnAll()
        {
            for (int i = EnemyCharacter.All.Count - 1; i >= 0; i--)
            {
                EnemyCharacter enemy = EnemyCharacter.All[i];
                if (enemy != null)
                {
                    Object.Destroy(enemy.gameObject);
                }
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_defaults = null;
        }
    }
}
