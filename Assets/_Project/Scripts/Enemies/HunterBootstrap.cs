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
    /// The events only ask for placement: <see cref="HunterPlacement"/> does it in the frames
    /// after, at most one hunter a frame, so loading the world does not stall on building bodies.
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
        private static bool s_fillWanted;
        private static bool s_pruneWanted;
        private static PendingPair s_pending;
        private static HunterPlacement s_placement;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
            WorldEvents.Unloaded -= OnWorldUnloaded;
            WorldEvents.Unloaded += OnWorldUnloaded;
            WorldEvents.AreaChanged -= OnAreaChanged;
            WorldEvents.AreaChanged += OnAreaChanged;
            WorldEvents.OriginShifted -= OnOriginShifted;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        // The second member of a pair started last frame stands where the first was placed beside.
        private static void OnOriginShifted(Vector3 offset)
        {
            if (s_pending != null)
            {
                s_pending.SecondPosition += offset;
            }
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

            s_pruneWanted = true;
            WantFill();
        }

        private static void OnWorldUnloaded()
        {
            DespawnHunters();
            s_fillWanted = false;
            s_pruneWanted = false;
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

            WantFill();
        }

        private static void WantFill()
        {
            s_fillWanted = true;
            if (s_placement == null)
            {
                s_placement = new GameObject("Hunter Placement").AddComponent<HunterPlacement>();
            }

            s_placement.enabled = true;
        }

        /// <summary>
        /// One frame of placement: the second member of a pair started last frame, or a prune and
        /// the first member of the next pair. False when there is nothing left to do.
        /// </summary>
        internal static bool Step()
        {
            if (s_pending != null)
            {
                FinishPair();
                return true;
            }

            if (!s_fillWanted)
            {
                return false;
            }

            s_fillWanted = false;
            IWorld world = WorldEvents.Current;
            if (RunMode.IsWalk || world == null || !GameScenes.IsLabyrinthActive)
            {
                s_pruneWanted = false;
                return false;
            }

            if (s_pruneWanted)
            {
                s_pruneWanted = false;
                Prune();
            }

            // A pair was started: look for the next one once it stands.
            s_fillWanted = Fill(world);
            return s_fillWanted || s_pending != null;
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
                bool firstOn = OnNavMesh(camp.First);
                bool secondOn = OnNavMesh(camp.Second);
                if (firstOn || secondOn)
                {
                    // A living member left off the loaded NavMesh would only have its agent fail to
                    // register again at every NavMesh update: it goes, its partner keeps the camp.
                    RemoveIfAliveOffMesh(camp.First, firstOn);
                    RemoveIfAliveOffMesh(camp.Second, secondOn);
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

        // Starts at most one pair (its first member stands this frame, the second the next).
        private static bool Fill(IWorld world)
        {
            EnemyConfig config = LoadConfig();
            int pairCount = Mathf.Max(0, config.Count / 2);
            PlayerCharacter player = PlayerCharacter.Instance;
            if (pairCount == 0 || player == null || player.Camera == null || player.Health.IsDead)
            {
                return false;
            }

            int living = 0;
            for (int i = 0; i < s_camps.Count; i++)
            {
                if (s_camps[i].IsAlive)
                {
                    living++;
                }
            }

            if (living >= pairCount)
            {
                return false;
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
            for (int k = 0; k < s_order.Count; k++)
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

                // Both slots are held before the first member stands (the second lands next
                // frame), so a sentry or procession cannot take its place in between.
                if (!EnemyBootstrap.TryReserveSlots(2))
                {
                    return false;
                }

                var random = new System.Random(world.Seed ^ spot.Id.GetHashCode() ^ 0x48E7);
                if (!TryStartPair(config, camp, random, spot.Id, world.RegionDepth))
                {
                    EnemyBootstrap.ReleaseReservedSlots(2);
                    EnemyBootstrap.ReleaseSpot(spot.Id);
                    continue;
                }

                EnemyBootstrap.ConsumeReservedSlot();
                return living + 1 < pairCount;
            }

            return false;
        }

        private static bool TryStartPair(EnemyConfig config, Vector3 camp, System.Random random, long spotId, int depth)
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
            float health = config.MaxHealth * LostPopulation.Strength(depth);
            first.Health.Initialize(health);
            s_pending = new PendingPair(config, spotId, first, b, faceB, secondSeed, health);
            return true;
        }

        private static void FinishPair()
        {
            PendingPair pending = s_pending;
            s_pending = null;
            EnemyCharacter first = pending.First;
            if (first == null || first.IsDead)
            {
                // Gone in the frame between (the world was torn down, or it was killed: then the
                // pair must not come back whole, like a camp with a member killed).
                if (first != null)
                {
                    EnemyBootstrap.KillSpot(pending.SpotId);
                }

                EnemyBootstrap.ReleaseReservedSlots(1);
                EnemyBootstrap.ReleaseSpot(pending.SpotId);
                s_fillWanted = true;
                return;
            }

            // The NavMesh may have been rebuilt since the place was sampled: sample it again,
            // else stand beside the first.
            Vector3 place = pending.SecondPosition;
            if (!SampleGround(ref place))
            {
                place = first.transform.position;
                if (!SampleGround(ref place))
                {
                    EnemyBootstrap.ReleaseReservedSlots(1);
                    EnemyBootstrap.ReleaseSpot(pending.SpotId);
                    Remove(first);
                    s_fillWanted = true;
                    return;
                }
            }

            EnemyCharacter second = EnemyCharacter.Spawn(pending.Config, place, pending.SecondFacing, pending.SecondSeed);
            EnemyBootstrap.ConsumeReservedSlot();
            second.Health.Initialize(pending.Health);
            var record = new Camp(pending.SpotId, first, second);
            s_camps.Add(record);
            // A pair that dies together leaves its camp empty for the rest of the run (and in the save).
            first.Health.Died += _ => OnMemberDied(record);
            second.Health.Died += _ => OnMemberDied(record);
            LinkPair(s_nextPair++, first, second);
            int living = 0;
            for (int i = 0; i < s_camps.Count; i++)
            {
                if (s_camps[i].IsAlive)
                {
                    living++;
                }
            }

            Debug.Log($"[Hunters] Placed 1 pairs; {living} living pairs in the area.");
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

        private static void RemoveIfAliveOffMesh(EnemyCharacter enemy, bool onNavMesh)
        {
            if (!onNavMesh && enemy != null && !enemy.IsDead)
            {
                Remove(enemy);
            }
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

        private static void DespawnHunters()
        {
            if (s_pending != null)
            {
                EnemyBootstrap.ReleaseReservedSlots(1);
                EnemyBootstrap.ReleaseSpot(s_pending.SpotId);
                s_pending = null;
            }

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

        private sealed class PendingPair
        {
            public PendingPair(EnemyConfig config, long spotId, EnemyCharacter first, Vector3 secondPosition, Quaternion secondFacing, int secondSeed, float health)
            {
                Config = config;
                SpotId = spotId;
                First = first;
                SecondPosition = secondPosition;
                SecondFacing = secondFacing;
                SecondSeed = secondSeed;
                Health = health;
            }

            public EnemyConfig Config { get; }
            public long SpotId { get; }
            public EnemyCharacter First { get; }
            public Vector3 SecondPosition { get; set; }
            public Quaternion SecondFacing { get; }
            public int SecondSeed { get; }
            public float Health { get; }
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
            s_fillWanted = false;
            s_pruneWanted = false;
            s_pending = null;
            s_placement = null;
        }
    }
}
