using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Keeps hunting pairs in the loaded area, the way <see cref="EnemyBootstrap"/> keeps the Lost:
    /// on every <see cref="WorldEvents.AreaChanged"/> pairs that lost the ground are removed and new
    /// ones are placed at enemy spots (stable ids, shared reservations with the Lost) beside lit
    /// campfires, else at the farthest spots, out of sight and at least 48 m from the player.
    /// A pair that dies is remembered by its spot id for the rest of the run and in the save.
    /// Origin shifts move hunters with every other enemy in <see cref="EnemyBootstrap"/>.
    /// </summary>
    public static class HunterBootstrap
    {
        private const float PairSeparation = 2.2f;
        private const float FireSampleRadius = 3f;

        /// <summary>Living hunters keep other pairs this far away.</summary>
        private const float CampSpacing = 30f;

        private static readonly List<Camp> s_camps = new List<Camp>();
        private static readonly List<Vector3> s_positions = new List<Vector3>();
        private static readonly List<Vector3> s_hunters = new List<Vector3>();
        private static readonly List<int> s_order = new List<int>();
        private static readonly Plane[] Frustum = new Plane[6];
        private static EnemyConfig s_defaults;
        private static bool s_listeningProps;
        private static int s_nextPair;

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
            DespawnHunters();
            if (RunMode.IsWalk || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            // Pairs are placed on AreaChanged and WorldProps.Changed, once NavMesh and fires exist.
            EnsurePropsListener();
        }

        private static void OnAreaChanged()
        {
            IWorld world = WorldEvents.Current;
            if (RunMode.IsWalk || world == null || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            Prune();
            Fill(world);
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
            if (RunMode.IsWalk || world == null || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            Fill(world);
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

        /// <summary>True when a living hunter stands within <paramref name="radius"/> of <paramref name="point"/>.</summary>
        public static bool IsNearLivingHunter(Vector3 point, float radius)
        {
            CollectLiving(s_positions);
            return HunterCamps.NearAny(point, s_positions, radius);
        }

        // Camps whose members lost the ground (the area moved on) go, and their spots are free again.
        private static void Prune()
        {
            for (int i = s_camps.Count - 1; i >= 0; i--)
            {
                Camp camp = s_camps[i];
                if (OnNavMesh(camp.First) || OnNavMesh(camp.Second))
                {
                    continue;
                }

                s_camps.RemoveAt(i);
                // A pair with one member killed must not come back whole when the player returns.
                if (camp.AnyDied)
                {
                    EnemyBootstrap.KillSpot(camp.Id);
                }

                EnemyBootstrap.ReleaseSpot(camp.Id);
                Remove(camp.First);
                Remove(camp.Second);
            }
        }

        private static void Fill(IWorld world)
        {
            EnemyConfig config = LoadConfig();
            int pairCount = Mathf.Max(0, config.Count / 2);
            PlayerCharacter player = PlayerCharacter.Instance;
            if (pairCount == 0 || player == null || player.Camera == null || player.Health.IsDead)
            {
                return;
            }

            int living = 0;
            for (int i = 0; i < s_camps.Count; i++)
            {
                if (s_camps[i].IsAlive)
                {
                    living++;
                }
            }

            int total = CountLivingEnemies();
            if (living >= pairCount || total + 2 > EnemyBootstrap.MaxEnemies)
            {
                return;
            }

            IReadOnlyList<WorldSpot> spots = world.EnemySpots;
            s_positions.Clear();
            for (int i = 0; i < spots.Count; i++)
            {
                s_positions.Add(spots[i].Position);
            }

            Camera camera = player.Camera;
            Vector3 eye = camera.transform.position;
            HunterCamps.Order(s_positions, WorldProps.LitFires, eye, s_order);
            GeometryUtility.CalculateFrustumPlanes(camera, Frustum);
            CollectLiving(s_hunters);
            int placed = 0;
            for (int k = 0; k < s_order.Count && living < pairCount && total + 2 <= EnemyBootstrap.MaxEnemies; k++)
            {
                WorldSpot spot = spots[s_order[k]];
                Vector3 camp = HunterCamps.CampAt(spot.Position, WorldProps.LitFires);
                if ((camp - eye).sqrMagnitude < HunterCamps.MinPlayerDistance * HunterCamps.MinPlayerDistance
                    || EnemyBootstrap.InView(Frustum, camp)
                    || HunterCamps.NearAny(camp, s_hunters, CampSpacing)
                    || !EnemyBootstrap.ReserveSpot(spot.Id))
                {
                    continue;
                }

                var random = new System.Random(world.Seed ^ spot.Id.GetHashCode() ^ 0x48E7);
                if (!TrySpawnPair(config, camp, random, spot.Id, world.RegionDepth))
                {
                    EnemyBootstrap.ReleaseSpot(spot.Id);
                    continue;
                }

                s_hunters.Add(camp);
                living++;
                total += 2;
                placed++;
            }

            if (placed > 0)
            {
                Debug.Log($"[Hunters] Placed {placed} pairs; {living} living pairs in the area.");
            }
        }

        private static bool TrySpawnPair(EnemyConfig config, Vector3 camp, System.Random random, long spotId, int depth)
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
            // EnemyAppearance uses the first roll for the outfit, before picking a body.
            int firstSeed = random.Next();
            int firstOutfit = new System.Random(firstSeed).Next(4);
            int secondSeed;
            do
            {
                secondSeed = random.Next();
            }
            while (new System.Random(secondSeed).Next(4) == firstOutfit);

            EnemyCharacter first = EnemyCharacter.Spawn(config, a, faceA, firstSeed);
            EnemyCharacter second = EnemyCharacter.Spawn(config, b, faceB, secondSeed);
            float health = config.MaxHealth * LostPopulation.Strength(depth);
            first.Health.Initialize(health);
            second.Health.Initialize(health);
            var record = new Camp(spotId, first, second);
            s_camps.Add(record);
            // A pair that dies together leaves its camp empty for the rest of the run (and in the save).
            first.Health.Died += _ => OnMemberDied(record);
            second.Health.Died += _ => OnMemberDied(record);
            LinkPair(s_nextPair++, first, second);
            return true;
        }

        private static void OnMemberDied(Camp camp)
        {
            camp.AnyDied = true;
            if (!camp.IsAlive)
            {
                EnemyBootstrap.KillSpot(camp.Id);
            }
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
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, FireSampleRadius, NavMesh.AllAreas))
            {
                point = hit.position;
                return true;
            }

            return false;
        }

        private static bool OnNavMesh(EnemyCharacter enemy)
        {
            return enemy != null && NavMesh.SamplePosition(enemy.transform.position, out _, 1.5f, NavMesh.AllAreas);
        }

        private static void Remove(EnemyCharacter enemy)
        {
            if (enemy != null)
            {
                Object.Destroy(enemy.gameObject);
            }
        }

        private static void CollectLiving(List<Vector3> into)
        {
            into.Clear();
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter enemy = all[i];
                if (enemy != null && !enemy.IsDead && enemy.Faction == EnemyFaction.Hunter)
                {
                    into.Add(enemy.transform.position);
                }
            }
        }

        private static int CountLivingEnemies()
        {
            int count = 0;
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && !all[i].IsDead)
                {
                    count++;
                }
            }

            return count;
        }

        private static void DespawnHunters()
        {
            for (int i = 0; i < s_camps.Count; i++)
            {
                EnemyBootstrap.ReleaseSpot(s_camps[i].Id);
            }

            s_camps.Clear();
            for (int i = EnemyCharacter.All.Count - 1; i >= 0; i--)
            {
                EnemyCharacter enemy = EnemyCharacter.All[i];
                if (enemy != null && enemy.Faction == EnemyFaction.Hunter)
                {
                    Object.Destroy(enemy.gameObject);
                }
            }
        }

        private sealed class Camp
        {
            public Camp(long id, EnemyCharacter first, EnemyCharacter second)
            {
                Id = id;
                First = first;
                Second = second;
            }

            public long Id { get; }
            public EnemyCharacter First { get; }
            public EnemyCharacter Second { get; }

            /// <summary>True once either member has been killed.</summary>
            public bool AnyDied { get; set; }

            public bool IsAlive => (First != null && !First.IsDead) || (Second != null && !Second.IsDead);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_defaults = null;
            s_listeningProps = false;
            s_camps.Clear();
            s_nextPair = 0;
        }
    }
}
