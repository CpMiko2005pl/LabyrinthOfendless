using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    public static class EnemyBootstrap
    {
        private static EnemyConfig s_defaults;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            WorldEvents.AreaChanged -= Refresh;
            WorldEvents.AreaChanged += Refresh;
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
            Refresh();
        }

        private static readonly List<(long id, EnemyCharacter enemy)> Residents = new();
        private static readonly LostPopulation Population = new();

        private static void Refresh()
        {
            IWorld world = WorldEvents.Current;
            if (world == null || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            // Nearby spawn spots disappear from the list even while their occupants are fighting.
            int alive = 0;
            for (int i = Residents.Count - 1; i >= 0; i--)
            {
                var (id, enemy) = Residents[i];
                if (enemy != null && UnityEngine.AI.NavMesh.SamplePosition(enemy.transform.position,
                    out _, 1.5f, UnityEngine.AI.NavMesh.AllAreas))
                {
                    if (!enemy.IsDead)
                    {
                        alive++;
                    }
                    continue;
                }

                Population.Release(id);
                Residents.RemoveAt(i);
                if (enemy != null)
                {
                    Object.Destroy(enemy.gameObject);
                }
            }

            EnemyConfig config = LoadConfig();
            int target = LostPopulation.Target(config.Count, world.RegionDepth);
            for (int i = 0; i < world.EnemySpots.Count && alive < target; i++)
            {
                WorldSpot spot = world.EnemySpots[i];
                if (!Population.TryReserve(spot.Id))
                {
                    continue;
                }

                int seed = world.Seed ^ spot.Id.GetHashCode();
                var facing = Quaternion.Euler(0f, (uint)seed % 360, 0f);
                EnemyCharacter enemy = EnemyCharacter.Spawn(config, spot.Position, facing, seed);
                enemy.Health.Initialize(config.MaxHealth * LostPopulation.Strength(world.RegionDepth));
                enemy.Health.Died += _ => Population.Kill(spot.Id);
                Residents.Add((spot.Id, enemy));
                alive++;
            }
        }

        private static void OnWorldUnloaded() => DespawnAll();

        private static void DespawnAll()
        {
            foreach (var resident in Residents)
            {
                if (resident.enemy != null)
                {
                    Object.Destroy(resident.enemy.gameObject);
                }
            }
            Residents.Clear();
            Population.Clear();
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Residents.Clear();
            Population.Clear();
            s_defaults = null;
        }
    }
}
