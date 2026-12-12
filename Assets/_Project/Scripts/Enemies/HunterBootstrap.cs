using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Places hunting pairs when a world becomes ready. Prefers lit campfires from
    /// <see cref="WorldProps"/>; otherwise the farthest enemy spots. Lives beside
    /// <see cref="EnemyBootstrap"/> so the tension director can rewrite Lost spawning freely.
    /// </summary>
    public static class HunterBootstrap
    {
        private const float PairSeparation = 2.2f;
        private const float FireSampleRadius = 3f;

        /// <summary>Camps closer than this to where the player woke are left to the Lost.</summary>
        private const float MinCampDistance = 48f;

        private static EnemyConfig s_defaults;
        private static bool s_listeningProps;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
            WorldEvents.Unloaded -= OnWorldUnloaded;
            WorldEvents.Unloaded += OnWorldUnloaded;
            WorldEvents.AreaChanged -= OnAreaChanged;
            WorldEvents.AreaChanged += OnAreaChanged;
        }

        /// <summary>The hunter config from Resources, or one with the defaults while the asset does not exist.</summary>
        public static EnemyConfig LoadConfig()
        {
            var config = Resources.Load<EnemyConfig>(EnemyConfig.HunterResourcePath);
            if (config != null)
            {
                return config;
            }

            if (s_defaults == null)
            {
                s_defaults = ScriptableObject.CreateInstance<EnemyConfig>();
                s_defaults.name = "HunterConfig (defaults)";
                s_defaults.hideFlags = HideFlags.DontSave;
                s_defaults.ConfigureAsHunterPrototype();
                s_defaults.ShareAppearanceFrom(EnemyBootstrap.LoadConfig());
            }

            return s_defaults;
        }

        private static void OnWorldReady(IWorld world)
        {
            if (!GameScenes.IsLabyrinthActive)
            {
                return;
            }

            DespawnHunters();
            EnsurePropsListener();
            SpawnForWorld(world);
        }

        private static void OnAreaChanged()
        {
            IWorld world = WorldEvents.Current;
            if (world == null || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            // Props finish a moment after the first AreaChanged; rebuild once campfires exist.
            if (CountHunters() == 0)
            {
                SpawnForWorld(world);
            }
        }

        private static void OnWorldUnloaded()
        {
            DespawnHunters();
            if (s_listeningProps)
            {
                WorldProps.Changed -= OnPropsChanged;
                s_listeningProps = false;
            }
        }

        private static void OnPropsChanged()
        {
            IWorld world = WorldEvents.Current;
            if (world == null || !GameScenes.IsLabyrinthActive || CountHunters() > 0)
            {
                return;
            }

            SpawnForWorld(world);
        }

        private static void EnsurePropsListener()
        {
            if (s_listeningProps)
            {
                return;
            }

            WorldProps.Changed += OnPropsChanged;
            s_listeningProps = true;
        }

        private static void SpawnForWorld(IWorld world)
        {
            EnemyConfig config = LoadConfig();
            int pairCount = Mathf.Max(0, config.Count / 2);
            if (pairCount == 0)
            {
                return;
            }

            List<Vector3> camps = CollectCamps(world, pairCount, world.PlayerSpawnPosition);
            var random = new System.Random(unchecked(world.Seed * 397) ^ 0x48E7);
            int spawned = 0;
            for (int i = 0; i < camps.Count && spawned < pairCount; i++)
            {
                if (TrySpawnPair(config, camps[i], random, spawned))
                {
                    spawned++;
                }
            }

            Debug.Log($"[Hunters] Placed {spawned} pairs ({spawned * 2} hunters) from {camps.Count} camps.");
        }

        private static List<Vector3> CollectCamps(IWorld world, int needed, Vector3 playerSpawn)
        {
            var camps = new List<Vector3>(needed);
            float minSqr = MinCampDistance * MinCampDistance;
            IReadOnlyList<Vector3> fires = WorldProps.LitFires;
            for (int i = 0; i < fires.Count && camps.Count < needed; i++)
            {
                if ((fires[i] - playerSpawn).sqrMagnitude >= minSqr)
                {
                    camps.Add(fires[i]);
                }
            }

            if (camps.Count >= needed)
            {
                return camps;
            }

            // Farthest enemy spots first: Lost take the nearest spread, hunters stay deeper.
            IReadOnlyList<Vector3> spots = world.EnemySpawnPoints;
            for (int i = spots.Count - 1; i >= 0 && camps.Count < needed; i--)
            {
                Vector3 spot = spots[i];
                if ((spot - playerSpawn).sqrMagnitude < minSqr || Near(camps, spot))
                {
                    continue;
                }

                camps.Add(spot);
            }

            return camps;
        }

        private static bool Near(List<Vector3> camps, Vector3 spot)
        {
            for (int i = 0; i < camps.Count; i++)
            {
                if ((camps[i] - spot).sqrMagnitude < 25f)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TrySpawnPair(EnemyConfig config, Vector3 camp, System.Random random, int pairId)
        {
            Vector3 right = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Vector3.right;
            Vector3 a = camp + right * (PairSeparation * 0.5f);
            Vector3 b = camp - right * (PairSeparation * 0.5f);
            if (!SampleGround(ref a) || !SampleGround(ref b))
            {
                a = camp;
                b = camp + right * PairSeparation;
                if (!SampleGround(ref a) || !SampleGround(ref b))
                {
                    return false;
                }
            }

            Quaternion faceA = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            Quaternion faceB = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
            EnemyCharacter first = EnemyCharacter.Spawn(config, a, faceA, random.Next());
            EnemyCharacter second = EnemyCharacter.Spawn(config, b, faceB, random.Next());
            LinkPair(pairId, first, second);
            return true;
        }

        private static void LinkPair(int pairId, EnemyCharacter first, EnemyCharacter second)
        {
            HunterCoordination left = first.gameObject.AddComponent<HunterCoordination>();
            HunterCoordination right = second.gameObject.AddComponent<HunterCoordination>();
            left.Bind(pairId, first, second);
            right.Bind(pairId, second, first);
        }

        private static bool SampleGround(ref Vector3 point)
        {
            if (UnityEngine.AI.NavMesh.SamplePosition(point, out UnityEngine.AI.NavMeshHit hit, FireSampleRadius, UnityEngine.AI.NavMesh.AllAreas))
            {
                point = hit.position;
                return true;
            }

            return false;
        }

        private static int CountHunters()
        {
            int count = 0;
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter enemy = all[i];
                if (enemy != null && enemy.Faction == EnemyFaction.Hunter)
                {
                    count++;
                }
            }

            return count;
        }

        private static void DespawnHunters()
        {
            for (int i = EnemyCharacter.All.Count - 1; i >= 0; i--)
            {
                EnemyCharacter enemy = EnemyCharacter.All[i];
                if (enemy != null && enemy.Faction == EnemyFaction.Hunter)
                {
                    Object.Destroy(enemy.gameObject);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_defaults = null;
            s_listeningProps = false;
        }
    }
}
