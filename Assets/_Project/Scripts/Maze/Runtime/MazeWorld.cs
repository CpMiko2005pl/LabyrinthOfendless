using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Lands;
using LabyrinthOfEndless.Maze.Landmarks;
using UnityEngine;
using UnityEngine.AI;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The generated world: an endless grid of regions that is built around the player and
    /// let go behind them. At the start it generates the home region, builds what surrounds
    /// the spawn point, builds the NavMesh for it and announces itself through
    /// <see cref="WorldEvents"/>; from then on the <see cref="WorldStreamer"/> keeps loading
    /// ahead of the player and the NavMesh follows in the background.
    /// <para>
    /// The world object must sit at the scene's origin, unrotated: scene positions and the
    /// positions under it are the same thing.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)] // before the decoration systems, which leave a frame alone when the world has been busy in it
    public sealed class MazeWorld : MonoBehaviour, IWorld
    {
        /// <summary>Seed used when nothing overrides it.</summary>
        public const int DefaultSeed = 1977;

        /// <summary>Everything this close to the spawn point is built before the world is announced, metres.</summary>
        public const float ReadyRadius = 120f;

        private const double StartBudgetMilliseconds = 8d;
        private const double StartSliceMilliseconds = 40d;
        private const double StreamBudgetMilliseconds = 1.2d;
        private const float SpotSampleRadius = 2f;
        private const float ViewerStep = 2f;
        private const float ViewerTurnCosine = 0.966f;
        private const float ViewerInterval = 0.5f;

        private const int LandmarkPatienceFrames = 20;

        /// <summary>The player still counts as inside a region this far south or west of its corner, metres.</summary>
        public const float BorderBefore = 1.5f;

        /// <summary>The player still counts as inside a region this far past its north or east edge: the boundary wall and a step more, metres.</summary>
        public const float BorderAfter = 3.5f;

        private readonly List<Vector3> _enemySpawnPoints = new List<Vector3>(64);
        private readonly List<WorldSpot> _enemySpots = new List<WorldSpot>(64);
        private readonly List<WorldSpot> _lootSpots = new List<WorldSpot>(64);
        private readonly List<WorldHideout> _hideouts = new List<WorldHideout>(32);
        private readonly List<float> _spotDistances = new List<float>(64);
        private MazeMaterialSet _materials;
        private LandMaterialSet _landMaterials;
        private WorldStreamer _streamer;
        private WorldNavMesh _navMesh;
        private LandmarkSystem _landmarks;
        private FarWallSystem _farWalls;
        private LandTracker _land;
        private WorldShifts _shifts;
        private ShiftDust _dust;
        private Func<Vector2Int, bool> _regionInUse;
        private int _landmarkWait;
        private RegionSettings _settings;
        private Vector3 _spawnLocal;
        private Vector3 _viewerPosition;
        private readonly List<StreamingPlanner.Viewer> _otherViewers = new List<StreamingPlanner.Viewer>(WorldPlayers.MaxPlayers);
        private Vector3 _viewerForward = Vector3.forward;
        private Vector3 _lastPlannedPosition;
        private Vector3 _lastPlannedForward;
        private float _nextPlanTime;
        private bool _planned;

        /// <summary>
        /// Set before the world starts to generate a particular seed, for tests and tools.
        /// Null means <see cref="DefaultSeed"/>. It is not cleared automatically.
        /// </summary>
        public static int? SeedOverride { get; set; }

        /// <summary>Set before the world starts to generate with other settings. Null means the defaults.</summary>
        public static RegionSettings SettingsOverride { get; set; }

        /// <summary>
        /// Whether the world re-centres itself on the player's region when they pass a gate
        /// (see <see cref="WorldEvents.OriginShifted"/>).
        /// </summary>
        public static bool OriginShiftEnabled { get; set; } = true;

        /// <summary>The world that exists right now (ready or still building), or null.</summary>
        public static MazeWorld Instance { get; private set; }

        /// <summary>Seed of the whole world.</summary>
        public int Seed { get; private set; }

        /// <summary>
        /// The region the player is in. Available from the first frame, before the world is
        /// ready. Its <see cref="RegionData.WorldOrigin"/> says where it lies in the scene.
        /// </summary>
        public RegionData Region { get; private set; }

        /// <summary>Coordinates of the region the player is in; (0, 0) is where they woke, +Y is toward the Beacon.</summary>
        public Vector2Int PlayerRegion { get; private set; }

        /// <summary>How many regions deep the player is: 0 at home, +1 for every gate passed toward the Beacon.</summary>
        public int RegionDepth => PlayerRegion.y;

        /// <summary>The land of the player's region; see <see cref="LandMap"/>.</summary>
        public LandKind Land => _land != null ? _land.Current : LandMap.Of(Seed, PlayerRegion);

        /// <summary>The region whose corner lies at the scene's origin right now.</summary>
        public Vector2Int OriginRegion => _streamer != null ? _streamer.OriginRegion : Vector2Int.zero;

        /// <summary>The fragments that are complete right now; each sits on its fragment root object.</summary>
        public IReadOnlyList<MazeFragment> Fragments => _streamer != null ? _streamer.LoadedFragments : Array.Empty<MazeFragment>();

        /// <summary>What loads and releases the fragments; its counters tell how the streaming fares.</summary>
        public WorldStreamer Streamer => _streamer;

        /// <summary>The NavMesh of the loaded area. Null until the world starts building.</summary>
        public WorldNavMesh Navigation => _navMesh;

        /// <summary>
        /// The Shift of this run: the version of every region the world knows and the clock of
        /// the next rebuild. Null until the world starts building.
        /// </summary>
        public WorldShifts Shifts => _shifts;

        /// <summary>The towers and great trees of every region the world knows.</summary>
        public LandmarkSystem Landmarks => _landmarks;

        /// <summary>The stand-ins for boundary walls whose fragments are not loaded.</summary>
        public FarWallSystem FarWalls => _farWalls;

        /// <summary>True once the surroundings of the spawn point and their NavMesh exist and <see cref="WorldEvents"/> has announced the world.</summary>
        public bool IsReady { get; private set; }

        public Vector3 PlayerSpawnPosition => _streamer != null ? _streamer.RegionPosition(WorldLayout.Home) + _spawnLocal : _spawnLocal;

        public Quaternion PlayerSpawnRotation { get; private set; } = Quaternion.identity;

        /// <summary>The Beacon lies to the north: +Z, from everywhere and for ever.</summary>
        public Vector3 BeaconDirection => Vector3.forward;

        public IReadOnlyList<Vector3> EnemySpawnPoints => _enemySpawnPoints;

        public IReadOnlyList<WorldSpot> EnemySpots => _enemySpots;

        public IReadOnlyList<WorldSpot> LootSpots => _lootSpots;

        public IReadOnlyList<WorldHideout> Hideouts => _hideouts;

        /// <summary>
        /// The object the world is streamed around. Null (the default) means the main camera;
        /// tools that walk the world without a player set their own.
        /// </summary>
        public Transform ViewerOverride { get; set; }

        /// <summary>Where the world thinks the viewer is, in the scene.</summary>
        public Vector3 ViewerPosition => _viewerPosition;

        /// <summary>Parts of <see cref="LastFrameMilliseconds"/>: following the viewer and planning what to load.</summary>
        public double LastPlanMilliseconds { get; private set; }

        /// <summary>Part of the last frame: taking finished fragments from the streaming thread.</summary>
        public double LastPumpMilliseconds { get; private set; }

        /// <summary>Part of the last frame: building a landmark.</summary>
        public double LastLandmarkMilliseconds { get; private set; }

        /// <summary>Part of the last frame: starting or finishing a NavMesh build.</summary>
        public double LastNavMeshMilliseconds { get; private set; }

        /// <summary>Part of the last frame: listing enemy and loot spots and telling the listeners of <c>AreaChanged</c>.</summary>
        public double LastSpotsMilliseconds { get; private set; }

        /// <summary>Main-thread time of the last origin shift, listeners included.</summary>
        public double LastShiftMilliseconds { get; private set; }

        /// <summary>Main-thread time of the longest origin shift so far.</summary>
        public double LongestShiftMilliseconds { get; private set; }

        /// <summary>How many times the origin has been moved.</summary>
        public int OriginShiftCount { get; private set; }

        /// <summary>The furthest from the scene's origin the viewer has been, metres.</summary>
        public float MaxViewerDistanceFromOrigin { get; private set; }

        /// <summary>Time spent generating the home region and planning its dressing.</summary>
        public double GenerationMilliseconds { get; private set; }

        /// <summary>Main-thread time spent on fragments until the world was ready.</summary>
        public double MeshBuildMilliseconds { get; private set; }

        /// <summary>Wall-clock time of the first NavMesh build.</summary>
        public double NavMeshBuildMilliseconds { get; private set; }

        /// <summary>Time from the start of the world until it was announced.</summary>
        public double ReadyMilliseconds { get; private set; }

        /// <summary>Triangles of the walls and ground that are loaded right now.</summary>
        public int TriangleCount => _streamer != null ? _streamer.TriangleCount : 0;

        public int VertexCount => _streamer != null ? _streamer.VertexCount : 0;

        /// <summary>
        /// The fragment of the player's region at the given fragment coordinates, or null if
        /// it is not loaded or out of range.
        /// </summary>
        public MazeFragment GetFragment(int fragmentX, int fragmentY)
        {
            return _streamer?.GetFragment(new FragmentKey(PlayerRegion, new Vector2Int(fragmentX, fragmentY)));
        }

        public float GetDepth(Vector3 worldPosition)
        {
            return Vector3.Dot(worldPosition - PlayerSpawnPosition, BeaconDirection);
        }

        /// <summary>Coordinates of the region a scene position lies in.</summary>
        public Vector2Int RegionAt(Vector3 worldPosition)
        {
            StreamingPlanner.Grid grid = _streamer.Grid;
            Vector2Int origin = _streamer.OriginRegion;
            return new Vector2Int(origin.x + Mathf.FloorToInt(worldPosition.x / grid.PitchX), origin.y + Mathf.FloorToInt(worldPosition.z / grid.PitchZ));
        }

        /// <summary>
        /// The basin of a cistern under a scene position, or null on ordinary floor; with it
        /// the position in the metres of its region.
        /// </summary>
        public WaterPool PoolAt(Vector3 worldPosition, out Vector2 regionPoint)
        {
            regionPoint = default;
            RegionBundle bundle = _streamer?.GetBundle(RegionAt(worldPosition));
            if (bundle == null)
            {
                return null;
            }

            RegionData region = bundle.Region;
            Vector3 local = region.WorldToRegion(worldPosition);
            regionPoint = new Vector2(local.x, local.z);
            int chamber = region.GetChamberIndexAtTile(MazeMetrics.WorldToTile(local.x), MazeMetrics.WorldToTile(local.z));
            if (chamber < 0)
            {
                return null;
            }

            IReadOnlyList<WaterPool> pools = bundle.Dressing.Pools;
            for (int i = 0; i < pools.Count; i++)
            {
                if (pools[i].Chamber == chamber)
                {
                    return pools[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Depth of the standing water at a scene position, metres; 0 on dry ground. In a
        /// cistern's basin or a flooded stretch of a marsh. See <see cref="WorldWater"/>.
        /// </summary>
        public float WaterDepthAt(Vector3 worldPosition)
        {
            WaterPool pool = PoolAt(worldPosition, out Vector2 point);
            if (pool != null)
            {
                return pool.WaterDepth(point);
            }

            RegionWater water = WaterAt(worldPosition, out point);
            return water != null ? water.WaterDepth(point.x, point.y) : 0f;
        }

        /// <summary>Height of the ground at a scene position, metres: 0, or below it in a cistern's basin or under a marsh's water.</summary>
        public float GroundHeightAt(Vector3 worldPosition)
        {
            WaterPool pool = PoolAt(worldPosition, out Vector2 point);
            if (pool != null)
            {
                return pool.FloorHeight(point);
            }

            RegionWater water = WaterAt(worldPosition, out point);
            return water != null ? water.GroundHeight(point.x, point.y) : 0f;
        }

        /// <summary>
        /// The standing water of the region under a scene position, or null where its land has
        /// none; with it the position in the metres of that region.
        /// </summary>
        public RegionWater WaterAt(Vector3 worldPosition, out Vector2 regionPoint)
        {
            regionPoint = default;
            RegionBundle bundle = _streamer?.GetBundle(RegionAt(worldPosition));
            RegionWater water = bundle?.Region.Water;
            if (water == null)
            {
                return null;
            }

            Vector3 local = bundle.Region.WorldToRegion(worldPosition);
            regionPoint = new Vector2(local.x, local.z);
            return water;
        }

        /// <summary>
        /// What covers the floor at a scene position (the land's <see cref="LandProfile.Underfoot"/>:
        /// leaf litter in the Dead Forest), not counting water; <see cref="GroundCover.Paving"/>
        /// outside the loaded regions and on wall tops. See <see cref="WorldGround"/>.
        /// </summary>
        public GroundCover GroundCoverAt(Vector3 worldPosition)
        {
            RegionBundle bundle = _streamer?.GetBundle(RegionAt(worldPosition));
            if (bundle == null)
            {
                return GroundCover.Paving;
            }

            RegionData region = bundle.Region;
            Vector3 local = region.WorldToRegion(worldPosition);
            if (!region.IsFloorTile(MazeMetrics.WorldToTile(local.x), MazeMetrics.WorldToTile(local.z)))
            {
                return GroundCover.Paving;
            }

            return LandProfiles.Of(region.Land).Underfoot;
        }

        private Func<Vector3, float> _waterDepthSource;
        private Func<Vector3, GroundCover> _groundCoverSource;

        private void Awake()
        {
            Instance = this;
            _waterDepthSource = WaterDepthAt;
            WorldWater.SetSource(_waterDepthSource, GroundHeightAt);
            _groundCoverSource = GroundCoverAt;
            WorldGround.SetSource(_groundCoverSource);
        }

        private IEnumerator Start()
        {
            var total = Stopwatch.StartNew();

            // The stone and ground shaders read this global; the weather takes it over later.
            WorldWetness.ResetToDefault();

            Seed = SeedOverride ?? DefaultSeed;
            _settings = SettingsOverride;
            _materials = MazeMaterialSet.Resolve();
            if (_materials.UsesFallback)
            {
                Debug.Log($"[MazeWorld] No complete '{MazeVisualSettings.ResourcePath}' asset in Resources: using plain grey materials. Run Tools/Labyrinth/Build World Materials.");
            }

            WorldOrigin.Publish(Vector2Int.zero, 0f, 0f);
            _streamer = new WorldStreamer(transform, Seed, _settings, _materials.Wall, _materials.Ground);
            // A continued run brings back the versions of the regions it knew; a new one starts at 0.
            _shifts = new WorldShifts(Seed, WorldShifts.TakePending());
            _streamer.Versions = _shifts.Versions;
            _regionInUse = IsRegionKept;
            RegisterSharedShift();
            _landMaterials = new LandMaterialSet(_materials.Wall, _materials.Ground, _materials.StandingWater, _materials.WetGround, _materials.DryGround, _materials.AshGround);
            WorldWaterLook.Publish(_materials.Settings);
            _streamer.LandMaterials = _landMaterials;
            _streamer.Loaded += OnFragmentLoaded;
            _streamer.Unloading += OnFragmentUnloading;
            // Towers and far walls wear the stone of their region's land.
            _landmarks = new LandmarkSystem(transform, _landMaterials.Wall, () => PropSystem.Instance != null ? PropSystem.Instance.BarkMaterial : null);
            _farWalls = new FarWallSystem(transform, _landMaterials.Wall);
            _streamer.RegionAdded += OnRegionAdded;
            _streamer.RegionRemoved += OnRegionRemoved;
            _navMesh = new WorldNavMesh();

            var watch = Stopwatch.StartNew();
            RegionBundle home = _streamer.GetBundleNow(WorldLayout.Home);
            GenerationMilliseconds = watch.Elapsed.TotalMilliseconds;
            Region = home.Region;
            PlayerRegion = WorldLayout.Home;
            _land = new LandTracker(Seed, PlayerRegion);

            _spawnLocal = Region.GetNodeCenter(Region.StartNode);
            PlayerSpawnRotation = Quaternion.LookRotation(MazeDirections.ToVector3(Region.StartFacing), Vector3.up);
            _viewerPosition = PlayerSpawnPosition;
            _viewerForward = MazeDirections.ToVector3(Region.StartFacing);

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[MazeWorld] World seed {0}: home region of {1} x {2} nodes generated and dressed in {3:F1} ms ({4} chambers, {5} dead ends, main route {6} m).",
                Seed, Region.NodesX, Region.NodesY, GenerationMilliseconds, Region.Chambers.Count, Region.DeadEnds.Count,
                (Region.MainRoute.Count - 1) * MazeMetrics.NodePitch));

            // The surroundings of the spawn point come first; the rest streams in afterwards.
            PlanStreaming(false);
            // This is loading time, so the main thread waits on the worker instead of idling
            // through whole frames, and only comes up for air now and then.
            var slice = Stopwatch.StartNew();
            double otherMilliseconds = 0d;
            while (!_streamer.IsCompleteWithin(ReadyRadius))
            {
                _landmarks.Update();
                if (_streamer.Pump(StartBudgetMilliseconds) == 0)
                {
                    _streamer.WaitForWork(5);
                }

                if (slice.Elapsed.TotalMilliseconds >= StartSliceMilliseconds)
                {
                    // What the rest of the game does with its frames during loading is not the world's time.
                    slice.Restart();
                    yield return null;
                    otherMilliseconds += slice.Elapsed.TotalMilliseconds;
                    slice.Restart();
                }
            }

            MeshBuildMilliseconds = _streamer.PumpMilliseconds;
            double surroundingsAt = total.Elapsed.TotalMilliseconds;
            int startFragments = _streamer.LoadedFragments.Count;

            // The NavMesh is built in the background; meanwhile the prop pools are filled.
            watch.Restart();
            _navMesh.MarkDirty();
            _streamer.HoldReleased = true;
            bool navMeshDone = _navMesh.Update(_streamer.LoadedFragments, _viewerPosition, NavMeshHalfExtent, true);

            var prewarm = Stopwatch.StartNew();
            PropSystem.Instance?.Prewarm();
            double prewarmMilliseconds = prewarm.Elapsed.TotalMilliseconds;

            while (!navMeshDone)
            {
                yield return null;
                navMeshDone = _navMesh.Update(_streamer.LoadedFragments, _viewerPosition, NavMeshHalfExtent, true);
            }

            _streamer.HoldReleased = false;
            _streamer.ReleaseHeld();
            NavMeshBuildMilliseconds = watch.Elapsed.TotalMilliseconds;

            // Fragments that arrived while the NavMesh was being built get theirs in the next round.
            RefreshSpots();
            PropSystem.Instance?.PublishIfChanged();

            IsReady = true;
            ReadyMilliseconds = total.Elapsed.TotalMilliseconds;
            _streamer.ResetStatistics();
            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[MazeWorld] Ready in {0:F0} ms. World seed {1}: home region {2:F1} ms, {3} fragments within {4:F0} m standing after {5:F0} ms (main thread {6:F0} ms of that, frames of the rest of the game {11:F0} ms), NavMesh {7:F0} ms, prop pools {10:F0} ms, enemy spots {8}, loot spots {9}.",
                ReadyMilliseconds, Seed, GenerationMilliseconds, startFragments, ReadyRadius, surroundingsAt, MeshBuildMilliseconds,
                NavMeshBuildMilliseconds, _enemySpots.Count, _lootSpots.Count, prewarmMilliseconds, otherMilliseconds));

            try
            {
                WorldEvents.RaiseReady(this);
            }
            catch (Exception exception)
            {
                // A listener that fails must not take the world down with it.
                Debug.LogException(exception);
            }

            yield return PreviewRig.CreateWhenNeeded(this);
        }

        private static float NavMeshHalfExtent => WorldStreamer.UnloadRadius + 2f * MazeMetrics.FragmentSize;

        /// <summary>Main-thread time the world took in its last frame: streaming, landmarks, NavMesh bookkeeping, origin shift.</summary>
        public double LastFrameMilliseconds { get; private set; }

        private void Update()
        {
            long started = Stopwatch.GetTimestamp();
            WorldWaterLook.Advance(Time.deltaTime);
            Tick();
            LastFrameMilliseconds = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
        }

        private void Tick()
        {
            if (!IsReady)
            {
                return;
            }

            long lap = Stopwatch.GetTimestamp();
            TrackViewer();
            RegionData viewed = _streamer.GetBundle(PlayerRegion)?.Region;
            bool anomaly = false;
            if (viewed != null)
            {
                Vector2Int tile = viewed.WorldToTile(_viewerPosition);
                int room = viewed.GetChamberIndexAtTile(tile.x, tile.y);
                anomaly = room >= 0 && viewed.Chambers[room].Kind == ChamberKind.Anomaly;
            }
            AnomalyPresence.Step(anomaly, Time.deltaTime);
            LastPlanMilliseconds = Lap(ref lap);

            // A landmark is built on a frame the streamer leaves free, or after a short wait.
            int pumped = _streamer.Pump(StreamBudgetMilliseconds);
            LastPumpMilliseconds = Lap(ref lap);
            if (_landmarks.PendingCount > 0 && (pumped == 0 || ++_landmarkWait >= LandmarkPatienceFrames))
            {
                _landmarkWait = 0;
                _landmarks.Update();
            }

            LastLandmarkMilliseconds = Lap(ref lap);
            bool shiftWanted = OriginShiftEnabled && PlayerRegion != _streamer.OriginRegion;
            NavMeshArea(out Vector3 navCentre, out float navHalfExtent);
            bool navMeshDone = _navMesh.Update(_streamer.LoadedFragments, navCentre, navHalfExtent, !shiftWanted);
            LastNavMeshMilliseconds = Lap(ref lap);
            LastSpotsMilliseconds = 0d;
            if (navMeshDone)
            {
                RefreshSpots();
                try
                {
                    WorldEvents.RaiseAreaChanged();
                }
                catch (Exception exception)
                {
                    // A listener that fails must not take the world down with it.
                    Debug.LogException(exception);
                }

                LastSpotsMilliseconds = Lap(ref lap);
            }

            // Meshes of released fragments are rewritten only when no NavMesh build reads them.
            _streamer.HoldReleased = _navMesh.IsBuilding;
            if (!_navMesh.IsBuilding)
            {
                _streamer.ReleaseHeld();
                if (shiftWanted)
                {
                    ShiftOrigin();
                }
            }

            StepShifts();
        }

        // ---- The Shift ----

        private void StepShifts()
        {
            float deltaTime = Time.deltaTime;
            // Co-op: only the host decides when the walls move; a client follows its changes.
            bool holding = !WorldShifts.Enabled || Dread.EpisodeActive || (WorldShifts.Holding != null && WorldShifts.Holding())
                || !WorldChanges.HasAuthority;
            ShiftStep step = _shifts.Advance(deltaTime, holding);
            float tremor = _shifts.Tremor;
            WorldTremor.Publish(tremor);
            // Dust still on its way down the walls settles after the ground goes still.
            if (tremor > 0f || (_dust != null && _dust.HasPending))
            {
                _dust ??= ShiftDust.Create(transform);
                _dust.Tick(tremor, _viewerPosition, deltaTime);
            }

            if (step == ShiftStep.WarningStarted)
            {
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "[MazeWorld] The labyrinth begins to shift ({0:F0} s of play, Shift {1}).", _shifts.Clock, _shifts.Count + 1));
                RaiseShiftComing();
                WorldChanges.Report(new WorldChange(WorldChangeKind.ShiftWarning, 0, _shifts.Count + 1));
            }
            else if (step == ShiftStep.Due)
            {
                RebuildNow();
            }
        }

        private static void RaiseShiftComing()
        {
            try
            {
                WorldEvents.RaiseShiftComing(ShiftSchedule.WarningSeconds);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        // ---- The Shift in co-op (docs/multiplayer.md) ----

        private readonly List<KeyValuePair<Vector2Int, int>> _shiftVersions = new List<KeyValuePair<Vector2Int, int>>();
        private readonly List<Vector2Int> _shiftRegions = new List<Vector2Int>();

        private void RegisterSharedShift()
        {
            WorldChanges.Register(WorldChangeKind.Shift, ApplySharedShift, null, CollectSharedShift);
            WorldChanges.Register(WorldChangeKind.ShiftWarning, ApplySharedWarning);
        }

        private void UnregisterSharedShift()
        {
            WorldChanges.Unregister(WorldChangeKind.Shift, ApplySharedShift);
            WorldChanges.Unregister(WorldChangeKind.ShiftWarning, ApplySharedWarning);
        }

        private void ApplySharedWarning(WorldChange change)
        {
            if (_shifts == null || _shifts.IsWarning)
            {
                return;
            }

            _shifts.WarnNow();
            RaiseShiftComing();
        }

        private void ApplySharedShift(WorldChange change)
        {
            if (_shifts == null || !WorldShifts.TryDecodeVersions(change.Text, _shiftVersions))
            {
                return;
            }

            AfterRebuild(_shifts.ApplyRemote(change.Value, _shiftVersions), false);
        }

        // For a player who joins: every region the Shift has changed, with its version.
        private void CollectSharedShift(List<WorldChange> into)
        {
            if (_shifts == null)
            {
                return;
            }

            _shifts.Versions.CopyRegionsTo(_shiftRegions);
            _shiftRegions.RemoveAll(region => _shifts.Versions.Get(region) == 0);
            into.Add(new WorldChange(WorldChangeKind.Shift, 0, _shifts.Count, text: WorldShifts.EncodeVersions(_shiftRegions, _shifts.Versions)));
        }

        /// <summary>
        /// Rebuilds the regions far behind the player now, without a warning. The Shift does it
        /// by itself on its clock (<see cref="WorldShifts"/>); this is for tests and tools.
        /// </summary>
        public IReadOnlyList<Vector2Int> RebuildNow()
        {
            IReadOnlyList<Vector2Int> rebuilt = _shifts.Rebuild(PlayerRegion, _regionInUse);
            WorldChanges.Report(new WorldChange(WorldChangeKind.Shift, 0, _shifts.Count, text: WorldShifts.EncodeVersions(rebuilt, _shifts.Versions)));
            return AfterRebuild(rebuilt, true);
        }

        private IReadOnlyList<Vector2Int> AfterRebuild(IReadOnlyList<Vector2Int> rebuilt, bool decidedHere)
        {
            for (int i = 0; i < rebuilt.Count; i++)
            {
                _streamer.ForgetRebuilt(rebuilt[i]);
            }

            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[MazeWorld] Shift {0}: {1} of {2} known regions rebuilt (player in {3},{4}); the next in {5:F0} s of play{6}.",
                _shifts.Count, rebuilt.Count, _shifts.Versions.Count, PlayerRegion.x, PlayerRegion.y, _shifts.SecondsToNext,
                decidedHere ? string.Empty : ", as the host decided"));
            try
            {
                WorldEvents.RaiseShifted(rebuilt);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }

            if (_shifts.Count == 1)
            {
                Announcements.Post("Labirynt się przesunął", "To, co za tobą, nie jest już tym samym miejscem.");
            }

            return rebuilt;
        }

        // ---- Viewer ----

        private void TrackViewer()
        {
            Transform viewer = ViewerOverride;
            if (viewer == null)
            {
                Camera camera = Camera.main;
                viewer = camera != null ? camera.transform : null;
            }

            if (viewer != null)
            {
                _viewerPosition = viewer.position;
                Vector3 forward = viewer.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > 1e-4f)
                {
                    _viewerForward = forward.normalized;
                }
            }

            MaxViewerDistanceFromOrigin = Mathf.Max(MaxViewerDistanceFromOrigin, new Vector2(_viewerPosition.x, _viewerPosition.z).magnitude);
            UpdatePlayerRegion();

            float time = Time.unscaledTime;
            if (!_planned
                || time >= _nextPlanTime
                || (_viewerPosition - _lastPlannedPosition).sqrMagnitude >= ViewerStep * ViewerStep
                || Vector3.Dot(_viewerForward, _lastPlannedForward) < ViewerTurnCosine)
            {
                PlanStreaming(true);
            }
        }

        private void PlanStreaming(bool allowUrgent)
        {
            _planned = true;
            _lastPlannedPosition = _viewerPosition;
            _lastPlannedForward = _viewerForward;
            _nextPlanTime = Time.unscaledTime + ViewerInterval;

            Vector3 regionCorner = _streamer.RegionPosition(PlayerRegion);
            Vector3 local = _viewerPosition - regionCorner;
            var viewer = new StreamingPlanner.Viewer(PlayerRegion, new Vector2(local.x, local.z), new Vector2(_viewerForward.x, _viewerForward.z));

            // Co-op: every other player is a viewer too, so the world, its NavMesh and its
            // enemies exist around each of them (docs/multiplayer.md). None in single player.
            _otherViewers.Clear();
            IReadOnlyList<IWorldPlayer> players = WorldPlayers.All;
            for (int i = 0; i < players.Count; i++)
            {
                IWorldPlayer other = players[i];
                if (other.IsLocal)
                {
                    continue;
                }

                Vector3 toOther = other.FeetPosition - regionCorner;
                Vector3 look = other.LookDirection;
                _otherViewers.Add(StreamingPlanner.Locate(_streamer.Grid, PlayerRegion, new Vector2(toOther.x, toOther.z), new Vector2(look.x, look.z)));
            }

            _streamer.SetViewers(viewer, _otherViewers, allowUrgent);
            VegetationSystem.Instance?.SetFocus(_viewerPosition);
        }

        // A region the Shift must not touch: something of it is built or wanted, or (co-op) another
        // player stands in it or next to it. In single player this is exactly the streamer's answer.
        private bool IsRegionKept(Vector2Int region)
        {
            if (_streamer.IsInUse(region))
            {
                return true;
            }

            for (int i = 0; i < _otherViewers.Count; i++)
            {
                Vector2Int other = _otherViewers[i].Region;
                if (Mathf.Abs(other.x - region.x) <= 1 && Mathf.Abs(other.y - region.y) <= 1)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Squared distance from <paramref name="position"/> to the nearest player: the viewer
        /// alone in single player (exactly as before), any remote player in co-op too.
        /// </summary>
        private float SquaredDistanceToPlayers(Vector3 position)
        {
            float best = (position - _viewerPosition).sqrMagnitude;
            IReadOnlyList<IWorldPlayer> players = WorldPlayers.All;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].IsLocal)
                {
                    continue;
                }

                best = Mathf.Min(best, (position - players[i].FeetPosition).sqrMagnitude);
            }

            return best;
        }

        // The NavMesh box: around the viewer in single player; around every player in co-op
        // (one box over all of them; NavMesh exists only where fragments are loaded).
        private void NavMeshArea(out Vector3 centre, out float halfExtent)
        {
            centre = _viewerPosition;
            halfExtent = NavMeshHalfExtent;
            IReadOnlyList<IWorldPlayer> players = WorldPlayers.All;
            if (players.Count < 2)
            {
                return;
            }

            Vector2 min = new Vector2(_viewerPosition.x, _viewerPosition.z);
            Vector2 max = min;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].IsLocal)
                {
                    continue;
                }

                Vector3 feet = players[i].FeetPosition;
                min = Vector2.Min(min, new Vector2(feet.x, feet.z));
                max = Vector2.Max(max, new Vector2(feet.x, feet.z));
            }

            Vector2 middle = (min + max) * 0.5f;
            centre = new Vector3(middle.x, _viewerPosition.y, middle.y);
            halfExtent = NavMeshHalfExtent + Mathf.Max(max.x - min.x, max.y - min.y) * 0.5f;
        }

        /// <summary>
        /// Which region the player is in, given the region they were in and where they stand
        /// relative to its corner (x, z). The region changes only once the player has cleared
        /// the boundary wall, so standing in a gateway does not flip it back and forth.
        /// </summary>
        public static Vector2Int TrackRegion(in StreamingPlanner.Grid grid, Vector2Int region, Vector2 local)
        {
            if (local.x < -BorderBefore || local.x > grid.PitchX + BorderAfter)
            {
                region.x += Mathf.FloorToInt(local.x / grid.PitchX);
            }

            if (local.y < -BorderBefore || local.y > grid.PitchZ + BorderAfter)
            {
                region.y += Mathf.FloorToInt(local.y / grid.PitchZ);
            }

            return region;
        }

        private void UpdatePlayerRegion()
        {
            Vector3 local = _viewerPosition - _streamer.RegionPosition(PlayerRegion);
            Vector2Int region = TrackRegion(_streamer.Grid, PlayerRegion, new Vector2(local.x, local.z));
            if (region == PlayerRegion)
            {
                return;
            }

            EnterRegion(region);
        }

        // Kept apart from the per-frame check above: a lambda's captured variables are
        // allocated where the method starts, so there it would cost garbage every frame.
        private void EnterRegion(Vector2Int region)
        {
            Vector2Int previous = PlayerRegion;
            PlayerRegion = region;
            Region = _streamer.GetBundleNow(region).Region;
            try
            {
                WorldEvents.RaiseRegionChanged(new RegionChange(previous, region, RegionDepth));
            }
            catch (Exception exception)
            {
                // A listener that fails must not take the world down with it.
                Debug.LogException(exception);
            }

            try
            {
                _land.Enter(region);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        // ---- Origin ----

        // The player's region becomes the origin: everything moves by whole regions, within
        // one frame, so nothing is ever far enough from the origin to lose precision.
        private void ShiftOrigin()
        {
            long started = Stopwatch.GetTimestamp();
            Vector3 offset = _streamer.Shift(PlayerRegion);
            double fragments = Lap(ref started);
            _navMesh.Shift(offset);
            double navMesh = Lap(ref started);
            _viewerPosition += offset;
            _lastPlannedPosition += offset;
            ShiftSpots(_enemySpots, offset);
            ShiftSpots(_lootSpots, offset);
            for (int i = 0; i < _hideouts.Count; i++)
            {
                _hideouts[i] = _hideouts[i].Shifted(offset);
            }
            for (int i = 0; i < _enemySpawnPoints.Count; i++)
            {
                _enemySpawnPoints[i] += offset;
            }

            VegetationSystem.Instance?.Shift(offset);
            PropSystem.Instance?.Shift(offset);
            _landmarks.Shift(offset);
            _farWalls.Shift(offset);
            WorldOrigin.Publish(_streamer.OriginRegion, _streamer.Grid.PitchX, _streamer.Grid.PitchZ);
            double decoration = Lap(ref started);
            Physics.SyncTransforms();
            double physics = Lap(ref started);
            OriginShiftCount++;

            try
            {
                WorldEvents.RaiseOriginShifted(offset);
            }
            catch (Exception exception)
            {
                // A listener that fails must not take the world down with it.
                Debug.LogException(exception);
            }

            double listeners = Lap(ref started);
            LastShiftMilliseconds = fragments + navMesh + decoration + physics + listeners;
            LongestShiftMilliseconds = Math.Max(LongestShiftMilliseconds, LastShiftMilliseconds);
            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[MazeWorld] Origin moved to region {0},{1} in {2:F2} ms: fragments {3:F2}, NavMesh {4:F2}, vegetation, props and landmarks {5:F2}, physics {6:F2}, listeners (player, enemies, atmosphere) {7:F2}.",
                _streamer.OriginRegion.x, _streamer.OriginRegion.y, LastShiftMilliseconds, fragments, navMesh, decoration, physics, listeners));
        }

        private static double Lap(ref long started)
        {
            long now = Stopwatch.GetTimestamp();
            double milliseconds = (now - started) * 1000.0 / Stopwatch.Frequency;
            started = now;
            return milliseconds;
        }

        private static void ShiftSpots(List<WorldSpot> spots, Vector3 offset)
        {
            for (int i = 0; i < spots.Count; i++)
            {
                WorldSpot spot = spots[i];
                spots[i] = new WorldSpot(spot.Id, spot.Region, spot.Position + offset);
            }
        }

        // ---- Places ----

        private void OnFragmentLoaded(MazeFragment fragment)
        {
            _navMesh.MarkDirty();
            _farWalls.SetLoaded(fragment.Key.Region, fragment.Key.Fragment, true);
        }

        private void OnFragmentUnloading(MazeFragment fragment)
        {
            _navMesh.MarkDirty();
            _farWalls.SetLoaded(fragment.Key.Region, fragment.Key.Fragment, false);
        }

        // A region is known long before any of it is built: what rises above the walls shows already.
        private void OnRegionAdded(RegionBundle bundle)
        {
            Vector3 position = _streamer.RegionPosition(bundle.Coordinates);
            _landmarks.Add(bundle.Region, bundle.Landmarks, position);
            _farWalls.Add(bundle.Region, position);
        }

        private void OnRegionRemoved(RegionBundle bundle)
        {
            _landmarks.Remove(bundle.Coordinates);
            _farWalls.Remove(bundle.Coordinates);
        }

        // Lists the places of the loaded area: enemy spots that stand on the NavMesh and are
        // not right next to the viewer, and the dead ends meant for loot; nearest first.
        private void RefreshSpots()
        {
            _enemySpots.Clear();
            _lootSpots.Clear();
            _hideouts.Clear();
            _enemySpawnPoints.Clear();

            foreach (RegionBundle bundle in _streamer.Bundles)
            {
                if (bundle.FragmentCount == 0)
                {
                    continue;
                }

                RegionData region = bundle.Region;
                float minDistance = region.Settings.MinEnemyPathDistance * 0.5f;
                IReadOnlyList<Vector2Int> enemyNodes = region.EnemySpawnNodes;
                for (int i = 0; i < enemyNodes.Count; i++)
                {
                    Vector2Int node = enemyNodes[i];
                    if (!IsNodeLoaded(region, node))
                    {
                        continue;
                    }

                    Vector3 position = region.RegionToWorld(region.GetNodeCenter(node));
                    if (SquaredDistanceToPlayers(position) < minDistance * minDistance)
                    {
                        continue;
                    }

                    if (NavMesh.SamplePosition(position, out NavMeshHit hit, SpotSampleRadius, NavMesh.AllAreas))
                    {
                        _enemySpots.Add(new WorldSpot(SpotId(region, 0, node), region.Coordinates, hit.position));
                    }
                }

                IReadOnlyList<Vector2Int> lootNodes = region.LootNodes;
                for (int i = 0; i < lootNodes.Count; i++)
                {
                    Vector2Int node = lootNodes[i];
                    if (IsNodeLoaded(region, node))
                    {
                        _lootSpots.Add(new WorldSpot(SpotId(region, 1, node), region.Coordinates, region.RegionToWorld(region.GetNodeCenter(node))));
                    }
                }

                IReadOnlyList<Vector2Int> hideouts = region.Hideouts;
                for (int i = 0; i < hideouts.Count; i++)
                {
                    Vector2Int node = hideouts[i];
                    if (IsNodeLoaded(region, node))
                    {
                        _hideouts.Add(MakeHideout(region, node));
                    }
                }
            }

            SortByDistance(_enemySpots);
            SortByDistance(_lootSpots);
            SortHideoutsByDistance();
            for (int i = 0; i < _enemySpots.Count; i++)
            {
                _enemySpawnPoints.Add(_enemySpots[i].Position);
            }
        }

        private static WorldHideout MakeHideout(RegionData region, Vector2Int node)
        {
            MazeDirection side = region.GetHideoutDoor(node.x, node.y);
            Vector3 outward = MazeDirections.ToVector3(side);
            Vector3 room = region.GetNodeCenter(node);
            Vector3 door = room + outward * ((MazeMetrics.CellSize + MazeMetrics.WallThickness) * 0.5f);
            var spot = new WorldSpot(SpotId(region, 2, node), region.Coordinates, region.RegionToWorld(room));
            return new WorldHideout(spot, region.RegionToWorld(door), outward, FragmentMeshBuilder.HideoutDoorWidth,
                FragmentMeshBuilder.HideoutDoorHeight, FragmentMeshBuilder.HideoutDoorDepth);
        }

        private void SortHideoutsByDistance()
        {
            for (int i = 1; i < _hideouts.Count; i++)
            {
                WorldHideout item = _hideouts[i];
                float distance = (item.Spot.Position - _viewerPosition).sqrMagnitude;
                int j = i - 1;
                while (j >= 0 && (_hideouts[j].Spot.Position - _viewerPosition).sqrMagnitude > distance)
                {
                    _hideouts[j + 1] = _hideouts[j];
                    j--;
                }

                _hideouts[j + 1] = item;
            }
        }

        private bool IsNodeLoaded(RegionData region, Vector2Int node)
        {
            var fragment = new Vector2Int(node.x / MazeMetrics.FragmentNodes, node.y / MazeMetrics.FragmentNodes);
            return _streamer.IsLoaded(new FragmentKey(region.Coordinates, fragment));
        }

        // A rebuilt region has new places: what was taken or killed in its old layout is not remembered for them.
        private static long SpotId(RegionData region, int kind, Vector2Int node)
        {
            Vector2Int coordinates = region.Coordinates;
            long id = ((long)(coordinates.x & 0xFFFFF) << 44)
                | ((long)(coordinates.y & 0xFFFFF) << 24)
                | ((long)kind << 20)
                | (uint)(node.y * region.NodesX + node.x);
            return WorldLayout.VersionedId(id, region.Version);
        }

        private void SortByDistance(List<WorldSpot> spots)
        {
            _spotDistances.Clear();
            for (int i = 0; i < spots.Count; i++)
            {
                _spotDistances.Add(SquaredDistanceToPlayers(spots[i].Position));
            }

            for (int i = 1; i < spots.Count; i++)
            {
                WorldSpot spot = spots[i];
                float distance = _spotDistances[i];
                int j = i - 1;
                while (j >= 0 && _spotDistances[j] > distance)
                {
                    spots[j + 1] = spots[j];
                    _spotDistances[j + 1] = _spotDistances[j];
                    j--;
                }

                spots[j + 1] = spot;
                _spotDistances[j + 1] = distance;
            }
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(WorldEvents.Current, this))
            {
                AnomalyPresence.Step(false, 2f);
                WorldEvents.RaiseUnloaded();
            }

            WorldWater.ClearSource(_waterDepthSource);
            WorldGround.ClearSource(_groundCoverSource);
            WorldTremor.Publish(0f);
            UnregisterSharedShift();
            if (Instance == this)
            {
                Instance = null;
            }

            IsReady = false;
            _streamer?.Dispose();
            _landmarks?.Dispose();
            _landmarks = null;
            _farWalls?.Dispose();
            _farWalls = null;
            _navMesh?.Dispose();
            _navMesh = null;
            WorldOrigin.Publish(Vector2Int.zero, 0f, 0f);

            _landMaterials?.Release();
            _landMaterials = null;
            WorldWaterLook.Clear();
            _materials?.Release();
            _materials = null;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }
    }
}
