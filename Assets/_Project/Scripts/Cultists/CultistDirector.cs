using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// Keeps the processions of the loaded regions (<see cref="ProcessionPlan"/>), the way
    /// <see cref="HunterBootstrap"/> keeps hunting pairs: placed out of the player's sight and at
    /// least <see cref="CultistRules.MinSpawnDistance"/> away, one Cultist a frame, only while their
    /// time lasts (dusk to dawn for most); taken away when their ground unloads, when they are far
    /// and out of sight, or at dawn when nobody sees them go. Killed Cultists are remembered by id
    /// with the other dead (<see cref="EnemyBootstrap.RememberKilled"/>), so they stay dead for the
    /// run and in the save. Origin shifts move the routes; the bodies move with every other enemy.
    /// No Cultists in walk mode.
    /// </summary>
    public static class CultistDirector
    {
        private const float EvaluateInterval = 1.5f;
        private const float VanishDistance = 40f;
        private const int StartAttempts = 10;

        private static readonly Dictionary<Vector2Int, ProcessionPlan> s_plans = new Dictionary<Vector2Int, ProcessionPlan>();
        private static readonly HashSet<long> s_killed = new HashSet<long>();
        private static readonly List<long> s_killedList = new List<long>();
        private static readonly List<Vector3> s_points = new List<Vector3>();
        private static readonly long[] s_one = new long[1];
        private static readonly Plane[] s_frustum = new Plane[6];

        private static CultistPlacement s_host;
        private static CultistProcession s_pending;
        private static int s_pendingReserved;
        private static int s_pendingNext;
        private static int s_pendingDepth;
        private static float s_timer;
        private static bool s_dirty;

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
            WorldEvents.Shifted -= OnShifted;
            WorldEvents.Shifted += OnShifted;
        }

        /// <summary>
        /// The labyrinth rebuilt some regions: a procession there would stand in the new walls,
        /// so it goes (the regions are far from the player) and the plan is made again for the
        /// new layout when the region loads.
        /// </summary>
        // Slots still held for the forming procession go back when it does.
        private static void ReleasePendingReservation()
        {
            if (s_pendingReserved > 0)
            {
                EnemyBootstrap.ReleaseReservedSlots(s_pendingReserved);
                s_pendingReserved = 0;
            }
        }

        private static void OnShifted(IReadOnlyList<Vector2Int> regions)
        {
            if (regions == null || regions.Count == 0)
            {
                return;
            }

            IReadOnlyList<CultistProcession> all = CultistProcession.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                CultistProcession procession = all[i];
                if (Contains(regions, procession.Plan.Region))
                {
                    if (procession == s_pending)
                    {
                        ReleasePendingReservation();
                        s_pending = null;
                    }

                    procession.Despawn();
                }
            }

            for (int i = 0; i < regions.Count; i++)
            {
                s_plans.Remove(regions[i]);
            }

            s_dirty = true;
        }

        private static bool Contains(IReadOnlyList<Vector2Int> regions, Vector2Int region)
        {
            for (int i = 0; i < regions.Count; i++)
            {
                if (regions[i] == region)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>A Cultist died: it stays dead for the run and in the save.</summary>
        internal static void RememberDead(long memberId)
        {
            s_one[0] = memberId;
            EnemyBootstrap.RememberKilled(s_one);
            s_killed.Add(memberId);
        }

        private static void OnWorldReady(IWorld world)
        {
            DespawnAll();
            s_plans.Clear();
            s_killed.Clear();
            CultistCapture.ResetForRun();
            if (RunMode.IsWalk || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            if (s_host == null)
            {
                s_host = new GameObject("Cultists").AddComponent<CultistPlacement>();
            }

            s_dirty = true;
        }

        private static void OnWorldUnloaded()
        {
            DespawnAll();
            s_plans.Clear();
        }

        private static void OnAreaChanged()
        {
            s_dirty = true;
        }

        private static void OnOriginShifted(Vector3 offset)
        {
            IReadOnlyList<CultistProcession> all = CultistProcession.All;
            for (int i = 0; i < all.Count; i++)
            {
                all[i].Shift(offset);
            }
        }

        /// <summary>One frame of the director: the next Cultist of a forming procession, or a periodic look round.</summary>
        internal static void Step(float deltaTime)
        {
            if (s_pending != null)
            {
                PlaceNextMember();
                return;
            }

            s_timer -= deltaTime;
            if (!s_dirty && s_timer > 0f)
            {
                return;
            }

            s_timer = EvaluateInterval;
            s_dirty = false;
            MazeWorld world = MazeWorld.Instance;
            PlayerCharacter player = PlayerCharacter.Instance;
            if (RunMode.IsWalk || world == null || world.Streamer == null || WorldEvents.Current == null
                || !GameScenes.IsLabyrinthActive || player == null || player.Camera == null)
            {
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(player.Camera, s_frustum);
            Prune(world, player.transform.position);
            if (!player.Health.IsDead)
            {
                Fill(world, player);
            }
        }

        private static void Prune(MazeWorld world, Vector3 player)
        {
            IReadOnlyList<CultistProcession> all = CultistProcession.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                CultistProcession procession = all[i];
                if (procession == s_pending)
                {
                    continue;
                }

                bool far = procession.NearestSqr(player) > CultistRules.DespawnDistance * CultistRules.DespawnDistance
                    && procession.Living > 0;
                bool seen = procession.AnyInView(s_frustum);
                bool offDuty = !CultistRules.Walks(Atmosphere.Darkness, procession.Plan.WalksByDay)
                    && procession.RousedCount == 0 && !seen
                    && procession.NearestSqr(player) > VanishDistance * VanishDistance;
                bool lost = !RegionLoaded(world, procession.Plan) || !procession.AnyOnNavMesh();
                if (lost || (far && !seen) || offDuty)
                {
                    procession.Despawn();
                }
            }
        }

        private static void Fill(MazeWorld world, PlayerCharacter player)
        {
            if (CultistProcession.All.Count >= CultistRules.MaxProcessions)
            {
                return;
            }

            EnemyBootstrap.CopyKilled(s_killedList);
            for (int i = 0; i < s_killedList.Count; i++)
            {
                s_killed.Add(s_killedList[i]);
            }

            Vector3 eye = player.Camera.transform.position;
            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                ProcessionPlan plan = PlanFor(bundle.Region);
                if (plan == null || IsPresent(plan.Id) || !CultistRules.Walks(Atmosphere.Darkness, plan.WalksByDay))
                {
                    continue;
                }

                int alive = 0;
                for (int m = 0; m < plan.Size; m++)
                {
                    alive += s_killed.Contains(ProcessionPlan.MemberId(plan.Id, m)) ? 0 : 1;
                }

                // All alive members are held up front: placed one a frame, they must not
                // lose their slots to a pair's second member or a catwalk sentry meanwhile.
                if (alive == 0 || !EnemyBootstrap.TryReserveSlots(alive))
                {
                    continue;
                }

                if (TryStart(bundle.Region, plan, alive, eye))
                {
                    return;
                }

                EnemyBootstrap.ReleaseReservedSlots(alive);
            }
        }

        private static bool TryStart(RegionData region, ProcessionPlan plan, int alive, Vector3 eye)
        {
            ProcessionRoute route = BuildRoute(region, plan);
            float tail = (alive - 1) * CultistRules.Spacing;
            if (route.Length < tail * 2f + 6f)
            {
                return false;
            }

            int direction = plan.Start < 0.5f ? 1 : -1;
            for (int attempt = 0; attempt < StartAttempts; attempt++)
            {
                float fraction = Mathf.Repeat(plan.Start + attempt * 0.1f, 1f);
                float leader = tail + fraction * (route.Length - 2f * tail);
                if (!StartIsFair(route, leader, direction, alive, eye))
                {
                    continue;
                }

                var host = new GameObject("Cultist Procession " + plan.Region);
                CultistProcession procession = host.AddComponent<CultistProcession>();
                procession.Begin(plan, route, leader, direction, (int)(plan.Id ^ (plan.Id >> 32)));
                s_pending = procession;
                s_pendingReserved = alive;
                s_pendingNext = 0;
                s_pendingDepth = plan.Region.y;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Starts <paramref name="plan"/> at once in <paramref name="region"/> with its leader
        /// <paramref name="leaderDistance"/> metres along the route, walking toward its end
        /// (<paramref name="direction"/> +1) or start (-1), whatever the player sees: for look
        /// checks and scripted scenes. The members are placed over the next frames.
        /// </summary>
        public static CultistProcession Summon(RegionData region, ProcessionPlan plan, float leaderDistance, int direction)
        {
            if (region == null || plan == null || s_host == null || s_pending != null)
            {
                return null;
            }

            ProcessionRoute route = BuildRoute(region, plan);
            var host = new GameObject("Cultist Procession " + plan.Region);
            CultistProcession procession = host.AddComponent<CultistProcession>();
            procession.Begin(plan, route, leaderDistance, direction, (int)(plan.Id ^ (plan.Id >> 32)));
            s_pending = procession;
            s_pendingReserved = EnemyBootstrap.TryReserveSlots(plan.Size) ? plan.Size : 0;
            s_pendingNext = 0;
            s_pendingDepth = plan.Region.y;
            return procession;
        }

        /// <summary>The route of <paramref name="plan"/> in the scene, on the NavMesh where it is loaded.</summary>
        public static ProcessionRoute BuildRoute(RegionData region, ProcessionPlan plan)
        {
            s_points.Clear();
            for (int i = 0; i < plan.Route.Count; i++)
            {
                Vector3 point = region.RegionToWorld(region.GetNodeCenter(plan.Route[i]));
                if (NavMesh.SamplePosition(point, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
                {
                    point = hit.position;
                }

                s_points.Add(point);
            }

            return new ProcessionRoute(s_points);
        }

        // Every place in the file is on the ground, far from the player and out of the frame.
        private static bool StartIsFair(ProcessionRoute route, float leader, int direction, int count, Vector3 eye)
        {
            for (int slot = 0; slot < count; slot++)
            {
                Vector3 point = route.PointAt(ProcessionRoute.SlotDistance(leader, direction, slot, CultistRules.Spacing, route.Length));
                if (!OutOfSight(point, eye, s_frustum) || !NavMesh.SamplePosition(point, out _, 1f, NavMesh.AllAreas))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// True when a Cultist may appear at <paramref name="point"/>: at least
        /// <see cref="CultistRules.MinSpawnDistance"/> from the eye and outside the view frustum.
        /// </summary>
        public static bool OutOfSight(Vector3 point, Vector3 eye, Plane[] frustum)
        {
            return (point - eye).sqrMagnitude >= CultistRules.MinSpawnDistance * CultistRules.MinSpawnDistance
                && !EnemyBootstrap.InView(frustum, point);
        }

        // One Cultist this frame; the procession walks once the last is placed.
        private static void PlaceNextMember()
        {
            CultistProcession procession = s_pending;
            if (procession == null)
            {
                s_pending = null;
                return;
            }

            ProcessionPlan plan = procession.Plan;
            while (s_pendingNext < plan.Size && s_killed.Contains(ProcessionPlan.MemberId(plan.Id, s_pendingNext)))
            {
                s_pendingNext++;
            }

            if (s_pendingNext >= plan.Size)
            {
                ReleasePendingReservation();
                s_pending = null;
                procession.Complete();
                return;
            }

            int index = s_pendingNext++;
            int slot = procession.Living;
            Vector3 point = procession.SlotPoint(slot);
            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 1.5f, NavMesh.AllAreas))
            {
                point = hit.position;
            }

            long id = ProcessionPlan.MemberId(plan.Id, index);
            int seed = (WorldEvents.Current != null ? WorldEvents.Current.Seed : 0) ^ id.GetHashCode();
            EnemyConfig config = CultistLook.Config;
            Quaternion facing = Quaternion.LookRotation(procession.Heading);
            EnemyCharacter enemy = EnemyCharacter.Spawn(config, point, facing, seed);
            enemy.Health.Initialize(config.MaxHealth * LostPopulation.Strength(s_pendingDepth));
            CultistLook.Dress(enemy, seed, slot == 0, CultistLook.RobeVariant(plan.Id, index));
            CultistTorch torch = CultistTorch.Give(enemy.transform, enemy.Animator, (uint)seed);
            procession.AddMember(index, enemy, torch);
            if (s_pendingReserved > 0)
            {
                EnemyBootstrap.ConsumeReservedSlot();
                s_pendingReserved--;
            }
        }

        private static ProcessionPlan PlanFor(RegionData region)
        {
            if (s_plans.TryGetValue(region.Coordinates, out ProcessionPlan plan) && (plan == null || plan.Version == region.Version))
            {
                return plan;
            }

            plan = ProcessionPlan.For(region);
            s_plans[region.Coordinates] = plan;
            return plan;
        }

        private static bool RegionLoaded(MazeWorld world, ProcessionPlan plan)
        {
            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                if (bundle.Coordinates == plan.Region && bundle.Version == plan.Version)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsPresent(long id)
        {
            IReadOnlyList<CultistProcession> all = CultistProcession.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Plan != null && all[i].Plan.Id == id)
                {
                    return true;
                }
            }

            return false;
        }

        private static void DespawnAll()
        {
            ReleasePendingReservation();
            s_pending = null;
            IReadOnlyList<CultistProcession> all = CultistProcession.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                if (all[i] != null)
                {
                    all[i].Despawn();
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_plans.Clear();
            s_killed.Clear();
            s_killedList.Clear();
            s_host = null;
            s_pending = null;
            s_pendingReserved = 0;
            s_pendingNext = 0;
            s_timer = 0f;
            s_dirty = false;
        }
    }
}
