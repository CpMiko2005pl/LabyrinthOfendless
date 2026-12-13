using System.Collections.Generic;
using System.Threading.Tasks;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>
    /// The hunters' catwalks of the loaded world (package AO part 3). Plans the regions of the Hunter
    /// Quarter as they load (<see cref="CatwalkPlanner"/>, one a frame), stands a run up once every
    /// fragment it touches is loaded and takes it down when one goes (<see cref="CatwalkStand"/>),
    /// keeps the hunters' NavMesh over the crowns (<see cref="CatwalkNavMesh"/>) in step, moves
    /// everything with the world's origin and plans again the regions the Shift rebuilt. Only hunters
    /// may walk the decks: the catwalk area is taken out of every other enemy's mask, and the hunters
    /// cross links by hand (<see cref="CatwalkClimbs"/>). A few lookouts keep watch on the runs out of
    /// the player's sight; one that sees the player calls the hunters round.
    /// </summary>
    public sealed class CatwalkField : MonoBehaviour
    {
        /// <summary>At most this many lookouts on the catwalks at once.</summary>
        public const int MaxLookouts = 3;

        /// <summary>A lookout is put up only this far from the player, out of sight.</summary>
        public const float LookoutMinDistance = 40f;

        public const float LookoutMaxDistance = 170f;

        /// <summary>A lookout that sees the player sends every hunter this close to look.</summary>
        public const float CallRange = 60f;

        public const float CallInterval = 25f;

        private const int MaxPlansAtOnce = 2;
        private const int MaxStandsPerFrame = 1;
        private const float LookoutCheckSeconds = 1f;
        private const float LookoutForget = 230f;

        private static readonly HashSet<long> s_fallen = new HashSet<long>();
        private static readonly Plane[] Frustum = new Plane[6];

        private readonly Dictionary<Vector2Int, (int version, List<CatwalkRun> runs)> _plans =
            new Dictionary<Vector2Int, (int, List<CatwalkRun>)>();

        private readonly Dictionary<Vector2Int, (int version, Task<(List<CatwalkRun> runs, double ms, System.Exception retry)> task)> _planning =
            new Dictionary<Vector2Int, (int, Task<(List<CatwalkRun>, double, System.Exception)>)>();

        private readonly Dictionary<long, CatwalkStand> _stands = new Dictionary<long, CatwalkStand>();
        private readonly List<CatwalkStand> _standList = new List<CatwalkStand>();
        // Persistent errors wait for the next streaming change instead of looping every frame.
        private readonly HashSet<Vector2Int> _failed = new HashSet<Vector2Int>();
        private readonly HashSet<long> _present = new HashSet<long>();
        private readonly HashSet<Vector2Int> _loaded = new HashSet<Vector2Int>();
        private readonly List<long> _removed = new List<long>();
        private readonly List<Vector2Int> _stale = new List<Vector2Int>();
        private readonly List<NavMeshBuildSource> _navSources = new List<NavMeshBuildSource>();
        private readonly Dictionary<long, Lookout> _lookouts = new Dictionary<long, Lookout>();
        private readonly List<long> _lookoutGone = new List<long>();
        private readonly List<EnemyCharacter> _rewarp = new List<EnemyCharacter>();
        private readonly CatwalkClimbs _climbs = new CatwalkClimbs();
        private readonly CatwalkCost _cost = new CatwalkCost();

        private PlayerCharacter _player;
        private CatwalkResources _resources;
        private CatwalkNavMesh _navMesh;
        private bool _dirty = true;
        private bool _navDirty;
        private float _nextLookoutCheck;

        /// <summary>Runs standing in the loaded world.</summary>
        public int StandCount => _stands.Count;

        public IReadOnlyList<CatwalkStand> Stands => _standList;

        public int LookoutCount => _lookouts.Count;

        public int ClimbingCount => _climbs.Count;

        /// <summary>What the catwalks have cost the main thread this run.</summary>
        public CatwalkCost Cost => _cost;

        /// <summary>The field of the current run, or null.</summary>
        public static CatwalkField Active { get; private set; }

        /// <summary>The hunters' NavMesh over the crowns, for tools and tests.</summary>
        public CatwalkNavMesh NavMesh => _navMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Equip;
            PlayerCharacter.Spawned += Equip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = null;
            s_fallen.Clear();
        }

        private static void Equip(PlayerCharacter player)
        {
            if (RunMode.IsWalk || !GameScenes.IsLabyrinthActive || player == null)
            {
                return;
            }

            if (Active != null)
            {
                Destroy(Active.gameObject);
            }

            s_fallen.Clear();
            var field = new GameObject("Catwalks").AddComponent<CatwalkField>();
            field._player = player;
        }

        private void Awake()
        {
            Active = this;
            _resources = CatwalkResources.Load();
            if (_resources == null || !_resources.IsComplete)
            {
                Debug.LogWarning("[Catwalks] Resources/" + CatwalkResources.ResourcePath
                    + " is missing or incomplete; run Tools/Labyrinth/Catwalks/Build Catwalk Assets. No catwalks this run.");
                _resources = null;
            }

            _navMesh = new CatwalkNavMesh();
            _navMesh.Built += OnNavBuilt;
        }

        private void OnEnable()
        {
            if (_resources == null)
            {
                // Without catwalks the hunters keep crossing links (hideout doors) on their own.
                return;
            }

            WorldEvents.AreaChanged += Refresh;
            WorldEvents.OriginShifted += Shift;
            WorldEvents.Shifted += OnRegionsRebuilt;
            EnemyCharacter.Spawned += Configure;
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                Configure(all[i]);
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (_resources == null)
            {
                return;
            }

            WorldEvents.AreaChanged -= Refresh;
            WorldEvents.OriginShifted -= Shift;
            WorldEvents.Shifted -= OnRegionsRebuilt;
            EnemyCharacter.Spawned -= Configure;
            _climbs.Clear();
            foreach (Lookout lookout in _lookouts.Values) lookout.Ambush.Cancel(lookout.Enemy);
            // Without the catwalks the hunters cross links on their own again.
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].Agent != null && all[i].Faction == EnemyFaction.Hunter)
                {
                    all[i].Agent.autoTraverseOffMeshLink = true;
                }
            }
        }

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
            }

            if (_resources != null && _cost.Frames > 0)
            {
                Debug.Log("[Catwalks] Cost this run: " + _cost);
            }

            foreach (CatwalkStand stand in _stands.Values)
            {
                if (stand != null)
                {
                    Destroy(stand.gameObject);
                }
            }

            foreach (Lookout lookout in _lookouts.Values)
            {
                if (lookout.Enemy != null)
                {
                    Destroy(lookout.Enemy.gameObject);
                }
            }

            _stands.Clear();
            _standList.Clear();
            _lookouts.Clear();
            if (_navMesh != null)
            {
                _navMesh.Built -= OnNavBuilt;
                _navMesh.Dispose();
                _navMesh = null;
            }
        }

        // Only hunters walk the decks; they cross links by hand while the catwalks are about.
        private static void Configure(EnemyCharacter enemy)
        {
            if (enemy == null || enemy.Agent == null)
            {
                return;
            }

            if (enemy.Faction == EnemyFaction.Hunter)
            {
                enemy.Agent.autoTraverseOffMeshLink = false;
            }
            else
            {
                enemy.Agent.areaMask &= ~CatwalkNavMesh.AreaMask;
            }
        }

        private void Refresh()
        {
            _failed.Clear();
            _dirty = true;
        }

        private void OnRegionsRebuilt(IReadOnlyList<Vector2Int> regions)
        {
            for (int i = 0; regions != null && i < regions.Count; i++)
            {
                _plans.Remove(regions[i]);
                _planning.Remove(regions[i]);
            }

            Refresh();
        }

        private void Shift(Vector3 offset)
        {
            foreach (CatwalkStand stand in _standList)
            {
                if (stand != null)
                {
                    stand.transform.position += offset;
                }
            }

            _climbs.Shift(offset);
            _navMesh.Shift(offset);
            // The enemies were moved before us; those over the crowns found no mesh to stand on yet.
            CollectOffMesh();
            if (!_navMesh.IsBuilding)
            {
                Rewarp();
            }

            _navDirty = true;
            Refresh();
        }

        private void OnNavBuilt()
        {
            Rewarp();
        }

        private void CollectOffMesh()
        {
            IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyCharacter enemy = all[i];
                if (enemy != null && !enemy.IsDead && enemy.Faction == EnemyFaction.Hunter && enemy.Agent != null
                    && enemy.Agent.enabled && !enemy.Agent.isOnNavMesh && !_climbs.IsClimbing(enemy.Agent)
                    && !_rewarp.Contains(enemy))
                {
                    _rewarp.Add(enemy);
                }
            }
        }

        private void Rewarp()
        {
            for (int i = 0; i < _rewarp.Count; i++)
            {
                EnemyCharacter enemy = _rewarp[i];
                if (enemy != null && !enemy.IsDead && enemy.Agent != null && enemy.Agent.enabled
                    && UnityEngine.AI.NavMesh.SamplePosition(enemy.transform.position, out NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas))
                {
                    enemy.Agent.Warp(hit.position);
                }
            }

            _rewarp.Clear();
        }

        private void LateUpdate()
        {
            MazeWorld world = MazeWorld.Instance;
            if (_resources == null || world == null || world.Streamer == null || WorldEvents.Current == null)
            {
                return;
            }

            long frame = _cost.Start();
            if (_dirty)
            {
                Sync(world);
            }

            long nav = _cost.Start();
            int starts = _navMesh.Starts;
            if (_navDirty)
            {
                _navDirty = false;
                _navSources.Clear();
                foreach (CatwalkStand stand in _standList)
                {
                    stand.CollectNavBoxes(_navSources, _navMesh.AgentRadius);
                }

                _navMesh.MarkDirty();
            }

            _navMesh.Update(_navSources);
            if (_navMesh.Starts != starts)
            {
                _cost.NavStart(nav);
            }

            _climbs.Tick(_standList, _resources.ClimbClip, Time.deltaTime);
            if (Time.time >= _nextLookoutCheck)
            {
                _nextLookoutCheck = Time.time + LookoutCheckSeconds;
                KeepLookouts(world);
            }

            CallFromAbove();
            _cost.Frame(frame);
        }

        private void Sync(MazeWorld world)
        {
            _dirty = false;
            _present.Clear();
            _loaded.Clear();
            int built = 0;
            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                _loaded.Add(bundle.Coordinates);
                if (!_plans.TryGetValue(bundle.Coordinates, out (int version, List<CatwalkRun> runs) plan) || plan.version != bundle.Version)
                {
                    if (!TryTakePlan(bundle, out plan))
                    {
                        // Planned on a worker thread; look again next frame.
                        if (!_failed.Contains(bundle.Coordinates)) _dirty = true;
                        KeepPresent(bundle.Coordinates);
                        continue;
                    }

                    _plans[bundle.Coordinates] = plan;
                }

                foreach (CatwalkRun run in plan.runs)
                {
                    if (!AllLoaded(world.Streamer, run))
                    {
                        continue;
                    }

                    if (_stands.ContainsKey(run.Id))
                    {
                        _present.Add(run.Id);
                        continue;
                    }

                    if (built >= MaxStandsPerFrame)
                    {
                        _dirty = true;
                        continue;
                    }

                    built++;
                    long building = _cost.Start();
                    CatwalkStand stand = CatwalkStand.Build(run, bundle.Region, _resources, transform);
                    _cost.Stand(building);
                    _stands.Add(run.Id, stand);
                    _standList.Add(stand);
                    _present.Add(run.Id);
                    _navDirty = true;
                }
            }

            _stale.Clear();
            foreach (Vector2Int region in _plans.Keys)
            {
                if (!_loaded.Contains(region))
                {
                    _stale.Add(region);
                }
            }

            foreach (Vector2Int region in _stale)
            {
                _plans.Remove(region);
            }

            // A plan still being made for a region that has gone is dropped when it is done.
            _stale.Clear();
            foreach (Vector2Int region in _planning.Keys)
            {
                if (!_loaded.Contains(region))
                {
                    _stale.Add(region);
                }
            }

            foreach (Vector2Int region in _stale)
            {
                _planning.Remove(region);
            }

            _removed.Clear();
            foreach (long id in _stands.Keys)
            {
                if (!_present.Contains(id))
                {
                    _removed.Add(id);
                }
            }

            foreach (long id in _removed)
            {
                CatwalkStand stand = _stands[id];
                _stands.Remove(id);
                _standList.Remove(stand);
                if (stand != null)
                {
                    Destroy(stand.gameObject);
                }

                _navDirty = true;
            }
        }

        // The plan of a region is made on a worker thread (the planner reads only the finished
        // bundle): true with the plan once it is ready, false while it is being made.
        private bool TryTakePlan(RegionBundle bundle, out (int version, List<CatwalkRun> runs) plan)
        {
            plan = default;
            if (_failed.Contains(bundle.Coordinates)) return false;
            if (_planning.TryGetValue(bundle.Coordinates, out var pending)
                && pending.version == bundle.Version)
            {
                if (!pending.task.IsCompleted)
                {
                    return false;
                }

                _planning.Remove(bundle.Coordinates);
                if (!pending.task.IsCompletedSuccessfully)
                {
                    _failed.Add(bundle.Coordinates);
                    Debug.LogError($"[Catwalks] Planning {bundle.Coordinates} failed: {pending.task.Exception?.GetBaseException()}");
                    return false;
                }

                var result = pending.task.Result;
                if (result.retry != null)
                {
                    Debug.LogWarning($"[Catwalks] Recovered on retry for {bundle.Coordinates}: {result.retry.Message}");
                }
                _cost.Plan(result.ms);
                plan = (bundle.Version, result.runs);
                return true;
            }

            // A stale task must not count against its own replacement.
            _planning.Remove(bundle.Coordinates);
            if (_planning.Count >= MaxPlansAtOnce)
            {
                return false;
            }

            RegionBundle source = bundle;
            _planning[bundle.Coordinates] = (bundle.Version, Task.Run(() =>
            {
                long started = CatwalkCost.Now();
                List<CatwalkRun> runs = CatwalkPlanner.PlanWithRetry(source, CatwalkPlanner.Plan, out var retry);
                return (runs, CatwalkCost.Since(started), retry);
            }));
            return false;
        }

        private static bool AllLoaded(WorldStreamer streamer, CatwalkRun run)
        {
            for (int i = 0; i < run.Fragments.Count; i++)
            {
                if (!streamer.IsLoaded(new FragmentKey(run.Region, run.Fragments[i])))
                {
                    return false;
                }
            }

            return true;
        }

        private void KeepPresent(Vector2Int region)
        {
            foreach (KeyValuePair<long, CatwalkStand> pair in _stands)
            {
                if (pair.Value != null && pair.Value.Run.Region == region)
                {
                    _present.Add(pair.Key);
                }
            }
        }

        // ---- Lookouts ---------------------------------------------------------------------------

        private void KeepLookouts(MazeWorld world)
        {
            PlayerCharacter player = _player;
            if (player == null || player.Camera == null)
            {
                return;
            }

            Vector3 eye = player.Camera.transform.position;
            _lookoutGone.Clear();
            int alive = 0;
            foreach (KeyValuePair<long, Lookout> pair in _lookouts)
            {
                EnemyCharacter enemy = pair.Value.Enemy;
                bool standing = _stands.ContainsKey(pair.Key);
                if (enemy == null || enemy.IsDead)
                {
                    // EnemyCorpses handles the pose and crows. The spawner owns unloading.
                    if (enemy != null && standing) continue;
                    if (enemy != null) Destroy(enemy.gameObject);
                    _lookoutGone.Add(pair.Key);
                    continue;
                }

                bool calm = enemy.Brain == null || !IsHunting(enemy.Brain.State);
                float far = Vector3.Distance(enemy.transform.position, eye);
                if ((!standing && (calm || enemy.Agent == null || !enemy.Agent.isOnNavMesh)) || far > LookoutForget)
                {
                    Destroy(enemy.gameObject);
                    _lookoutGone.Add(pair.Key);
                    continue;
                }

                alive++;
            }

            foreach (long id in _lookoutGone)
            {
                _lookouts.Remove(id);
            }

            if (alive >= MaxLookouts || _navMesh.BuildCount == 0 || _navMesh.IsBuilding || player.Health.IsDead)
            {
                return;
            }

            // Held until the lookout stands (or the search below gives up), so a pair's
            // second member keeps its own slot and this one cannot take it instead.
            if (!EnemyBootstrap.TryReserveSlots(1))
            {
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(player.Camera, Frustum);
            CatwalkStand best = null;
            float bestScore = float.MaxValue;
            foreach (CatwalkStand stand in _standList)
            {
                if (stand == null || _lookouts.ContainsKey(stand.Run.Id) || s_fallen.Contains(stand.Run.Id))
                {
                    continue;
                }

                Vector3 point = stand.Lookout;
                float distance = Vector3.Distance(point, eye);
                if (distance < LookoutMinDistance || distance > LookoutMaxDistance || EnemyBootstrap.InView(Frustum, point))
                {
                    continue;
                }

                // The nearest run that is far enough: the watch should be met, not left behind.
                if (distance < bestScore)
                {
                    bestScore = distance;
                    best = stand;
                }
            }

            if (best == null || !UnityEngine.AI.NavMesh.SamplePosition(best.Lookout, out NavMeshHit hit, 0.8f, CatwalkNavMesh.AreaMask))
            {
                EnemyBootstrap.ReleaseReservedSlots(1);
                return;
            }

            EnemyConfig config = HunterBootstrap.LoadConfig();
            Vector3 corridor = best.Run.Segments[0].Rotation * Vector3.forward;
            EnemyCharacter lookout = EnemyCharacter.Spawn(config, hit.position, Quaternion.LookRotation(corridor), best.Run.Seed);
            EnemyBootstrap.ConsumeReservedSlot();
            lookout.Health.Initialize(config.MaxHealth * LostPopulation.Strength(world.RegionDepth));
            long runId = best.Run.Id;
            lookout.Health.Died += _ => s_fallen.Add(runId);
            _lookouts.Add(runId, new Lookout(lookout));
            Debug.Log($"[Catwalks] Lookout up on run {runId:X} at {hit.position} ({bestScore:F0} m away); {_lookouts.Count} on watch.");
        }

        // A lookout that sees the player shouts the hunters round.
        private void CallFromAbove()
        {
            PlayerCharacter player = _player;
            if (player == null || _lookouts.Count == 0)
            {
                return;
            }

            foreach (Lookout lookout in _lookouts.Values)
            {
                EnemyCharacter enemy = lookout.Enemy;
                lookout.Ambush.Tick(enemy, player, _resources);
                if (enemy == null || enemy.IsDead || enemy.Brain == null || !enemy.Brain.IsSeeingPlayer || Time.time < lookout.NextCall)
                {
                    continue;
                }

                lookout.NextCall = Time.time + CallInterval;
                Vector3 target = player.transform.position;
                IReadOnlyList<EnemyCharacter> all = EnemyCharacter.All;
                for (int i = 0; i < all.Count; i++)
                {
                    EnemyCharacter other = all[i];
                    if (other != null && other != enemy && !other.IsDead && other.Faction == EnemyFaction.Hunter && other.Brain != null
                        && (other.transform.position - enemy.transform.position).sqrMagnitude < CallRange * CallRange)
                    {
                        other.Brain.AlertTo(target);
                    }
                }

                CatwalkEvents.RaiseLookoutCalled(enemy.transform.position + Vector3.up * 1.7f);
            }
        }

        private static bool IsHunting(EnemyState state)
        {
            return state == EnemyState.Investigate || state == EnemyState.Chase || state == EnemyState.Attack
                || state == EnemyState.Search || state == EnemyState.Track || state == EnemyState.Stagger;
        }

        private sealed class Lookout
        {
            public Lookout(EnemyCharacter enemy)
            {
                Enemy = enemy;
            }

            public EnemyCharacter Enemy { get; }

            public CatwalkAmbush Ambush { get; } = new CatwalkAmbush();
            public float NextCall { get; set; }
        }
    }
}
