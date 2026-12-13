using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Keeps the part of the endless world around a viewer built and lets the rest go.
    /// <para>
    /// One worker thread generates regions before they are needed, fills the vertex arrays of
    /// fragments (nearest first, those ahead of the camera before those behind) and bakes
    /// their colliders. The main thread only uploads finished meshes, attaches baked colliders
    /// and hands the fragment to the decorators, within a time budget per <see cref="Pump"/>.
    /// Fragments further than <see cref="UnloadRadius"/> are released: their decorations are
    /// taken back and the fragment object returns to a pool.
    /// </para>
    /// <para>
    /// Positions: the region <see cref="OriginRegion"/> has its corner at the origin of the
    /// root object; every other region lies whole region pitches away from it.
    /// </para>
    /// </summary>
    public sealed class WorldStreamer : IDisposable
    {
        /// <summary>Fragments nearer than this to the viewer are built, metres.</summary>
        public const float LoadRadius = 192f;

        /// <summary>Fragments further than this from the viewer are released, metres.</summary>
        public const float UnloadRadius = 240f;

        /// <summary>Regions are generated when the viewer comes this close to them, metres.</summary>
        public const float RegionRadius = LoadRadius + 96f;

        /// <summary>Regions without fragments are forgotten beyond this distance, metres.</summary>
        public const float RegionForgetRadius = UnloadRadius + 192f;

        /// <summary>A fragment this close to the viewer that is still missing is built on the spot, metres.</summary>
        public const float UrgentDistance = 12f;

        private const int MaxFilledWaiting = 4;
        private const int IdleMilliseconds = 3000;

        private readonly Transform _root;
        private readonly int _worldSeed;
        private readonly RegionSettings _settings;
        private readonly Material _wallMaterial;
        private readonly Material _groundMaterial;
        private readonly StreamingPlanner.Grid _grid;

        private readonly Dictionary<FragmentKey, Slot> _slots = new Dictionary<FragmentKey, Slot>(128);
        private readonly List<Slot> _waitingForRegion = new List<Slot>(32);
        private readonly List<MazeFragment> _loaded = new List<MazeFragment>(128);
        private readonly Stack<MazeFragment> _freeFragments = new Stack<MazeFragment>(32);
        private readonly List<MazeFragment> _heldFragments = new List<MazeFragment>(32);
        private readonly Dictionary<Vector2Int, RegionBundle> _bundles = new Dictionary<Vector2Int, RegionBundle>(8);
        private readonly HashSet<Vector2Int> _requestedRegions = new HashSet<Vector2Int>();
        private readonly List<FragmentKey> _wanted = new List<FragmentKey>(128);
        private readonly List<FragmentKey> _toUnload = new List<FragmentKey>(32);
        private readonly List<Vector2Int> _regionScratch = new List<Vector2Int>(8);
        private readonly FragmentMeshData _mainData = new FragmentMeshData();
        private readonly List<MazeFragment> _allFragments = new List<MazeFragment>(128);
        private readonly Stopwatch _stepWatch = new Stopwatch();

        // Shared with the worker thread, under the gate.
        private readonly object _gate = new object();
        private readonly List<Vector2Int> _regionJobs = new List<Vector2Int>(8);
        private readonly List<Slot> _fillJobs = new List<Slot>(128);
        private readonly Queue<Slot> _bakeJobs = new Queue<Slot>(8);
        private readonly Queue<RegionBundle> _doneRegions = new Queue<RegionBundle>(4);
        private readonly Queue<Slot> _doneFills = new Queue<Slot>(8);
        private readonly Queue<Slot> _doneBakes = new Queue<Slot>(8);
        private readonly Stack<FragmentMeshData> _freeData = new Stack<FragmentMeshData>(8);
        private readonly List<Exception> _workerErrors = new List<Exception>();
        private Thread _thread;
        private bool _cancel;
        private int _filledWaiting;
        private StreamingPlanner.Viewer _workerViewer;

        // Co-op: the other players' viewers (docs/multiplayer.md). Empty in single player,
        // where every decision is the primary viewer's alone, exactly as before.
        private readonly List<StreamingPlanner.Viewer> _workerOthers = new List<StreamingPlanner.Viewer>(4);
        private readonly List<StreamingPlanner.Viewer> _others = new List<StreamingPlanner.Viewer>(4);
        private readonly List<FragmentKey> _otherWanted = new List<FragmentKey>(256);
        private readonly HashSet<FragmentKey> _wantedSet = new HashSet<FragmentKey>();

        private StreamingPlanner.Viewer _viewer;
        private bool _hasViewer;
        private bool _disposed;

        private enum State
        {
            WaitingForRegion,
            Queued,
            Baking,
            Loaded,
        }

        private long _workerFillTicks;
        private long _workerBakeTicks;
        private int _workerFills;
        private int _workerBakes;

        private sealed class Slot
        {
            public FragmentKey Key;
            public State State;
            public RegionBundle Bundle;
            public FragmentMeshData Data;
            public MazeFragment Fragment;
            public float Priority;
            public volatile bool Cancelled;
            public int WallsMeshId;
            public int GroundMeshId;
            public double RequestedAt;
            public Exception Error;
        }

        public WorldStreamer(Transform root, int worldSeed, RegionSettings settings, Material wallMaterial, Material groundMaterial)
        {
            _root = root != null ? root : throw new ArgumentNullException(nameof(root));
            _worldSeed = worldSeed;
            _settings = settings != null ? settings.Clone() : new RegionSettings();
            _settings.Sanitize();
            _wallMaterial = wallMaterial;
            _groundMaterial = groundMaterial;
            _grid = new StreamingPlanner.Grid(_settings.NodesX, _settings.NodesY);
        }

        /// <summary>
        /// The materials of each land. Null (tests) leaves every fragment with the materials
        /// given to the constructor and shows no standing water.
        /// </summary>
        internal LandMaterialSet LandMaterials { get; set; }

        /// <summary>Raised on the main thread when a fragment has its meshes, colliders and decorators.</summary>
        public event Action<MazeFragment> Loaded;

        /// <summary>Raised on the main thread just before a loaded fragment is taken apart.</summary>
        public event Action<MazeFragment> Unloading;

        /// <summary>Raised on the main thread when a region has become known: generated, none of it built yet.</summary>
        public event Action<RegionBundle> RegionAdded;

        /// <summary>Raised on the main thread when a region the viewer has left far behind is forgotten.</summary>
        public event Action<RegionBundle> RegionRemoved;

        /// <summary>
        /// When true nothing is left to the worker thread or to later frames: every fragment
        /// the viewer wants is complete, decorations included, when <see cref="SetViewer"/>
        /// returns. For tests and tools.
        /// </summary>
        public bool Synchronous { get; set; }

        /// <summary>
        /// When true, released fragment objects are kept aside instead of being reused, until
        /// <see cref="ReleaseHeld"/>. Set while something else still reads their meshes.
        /// </summary>
        public bool HoldReleased { get; set; }

        public int WorldSeed => _worldSeed;

        /// <summary>
        /// The version every region is generated at (the Shift). Every region the streamer
        /// generates becomes known to it. Replace it only before the first region is asked for.
        /// </summary>
        public RegionVersions Versions { get; set; } = new RegionVersions();

        public StreamingPlanner.Grid Grid => _grid;

        /// <summary>The region whose corner lies at the origin of the root object.</summary>
        public Vector2Int OriginRegion { get; private set; }

        /// <summary>Fragments that are complete right now.</summary>
        public IReadOnlyList<MazeFragment> LoadedFragments => _loaded;

        /// <summary>Regions that are generated and kept right now.</summary>
        public IReadOnlyCollection<RegionBundle> Bundles => _bundles.Values;

        /// <summary>Fragments wanted but not complete yet.</summary>
        public int PendingCount => _slots.Count - _loaded.Count;

        /// <summary>Fragment objects ever made; stays flat once the pool has filled.</summary>
        public int CreatedFragmentCount { get; private set; }

        /// <summary>Fragment objects waiting for the next fragment.</summary>
        public int PooledFragmentCount => _freeFragments.Count + _heldFragments.Count;

        public int LoadCount { get; private set; }

        public int UnloadCount { get; private set; }

        /// <summary>Fragments that had to be built on the spot because the viewer was about to reach them.</summary>
        public int UrgentCount { get; private set; }

        public int RegionsGenerated { get; private set; }

        /// <summary>Fragments completed since the statistics were last reset.</summary>
        public int MeasuredLoadCount { get; private set; }

        /// <summary>Time fragments spent between being asked for and being complete, all together, seconds.</summary>
        public double TotalWaitSeconds { get; private set; }

        public double LongestWaitSeconds { get; private set; }

        /// <summary>Time the streaming thread has spent filling fragment meshes, on average per fragment, milliseconds.</summary>
        public double WorkerFillMilliseconds
        {
            get
            {
                lock (_gate)
                {
                    return _workerFills > 0 ? _workerFillTicks * 1000.0 / Stopwatch.Frequency / _workerFills : 0d;
                }
            }
        }

        /// <summary>Time the streaming thread has spent baking the colliders of a fragment, on average, milliseconds.</summary>
        public double WorkerBakeMilliseconds
        {
            get
            {
                lock (_gate)
                {
                    return _workerBakes > 0 ? _workerBakeTicks * 1000.0 / Stopwatch.Frequency / _workerBakes : 0d;
                }
            }
        }

        /// <summary>Main-thread time spent in <see cref="Pump"/>, all calls together.</summary>
        public double PumpMilliseconds { get; private set; }

        public double LongestPumpMilliseconds { get; private set; }

        /// <summary>Main-thread time spent writing vertex arrays into meshes.</summary>
        public double UploadMilliseconds { get; private set; }

        /// <summary>Main-thread time spent attaching colliders.</summary>
        public double ColliderMilliseconds { get; private set; }

        /// <summary>Main-thread time spent handing fragments to decorators and listeners, and taking them back.</summary>
        public double DecorationMilliseconds { get; private set; }

        /// <summary>Time the worker thread spent generating regions.</summary>
        public double RegionMilliseconds { get; private set; }

        public int TriangleCount { get; private set; }

        public int VertexCount { get; private set; }

        /// <summary>Where a region's corner lies under the root object right now.</summary>
        public Vector3 RegionPosition(Vector2Int region)
        {
            return new Vector3((region.x - OriginRegion.x) * _grid.PitchX, 0f, (region.y - OriginRegion.y) * _grid.PitchZ);
        }

        /// <summary>Where a fragment's corner lies under the root object right now.</summary>
        public Vector3 FragmentPosition(FragmentKey key)
        {
            return RegionPosition(key.Region) + new Vector3(key.Fragment.x * MazeMetrics.FragmentSize, 0f, key.Fragment.y * MazeMetrics.FragmentSize);
        }

        /// <summary>The fragment if it is complete, otherwise null.</summary>
        public MazeFragment GetFragment(FragmentKey key)
        {
            return _slots.TryGetValue(key, out Slot slot) && slot.State == State.Loaded ? slot.Fragment : null;
        }

        public bool IsLoaded(FragmentKey key)
        {
            return _slots.TryGetValue(key, out Slot slot) && slot.State == State.Loaded;
        }

        /// <summary>The region if it is generated, otherwise null.</summary>
        public RegionBundle GetBundle(Vector2Int region)
        {
            return _bundles.TryGetValue(region, out RegionBundle bundle) ? bundle : null;
        }

        /// <summary>The region, generated on the calling thread if it is not there yet.</summary>
        public RegionBundle GetBundleNow(Vector2Int region)
        {
            if (!_bundles.TryGetValue(region, out RegionBundle bundle))
            {
                bundle = RegionBundle.Generate(_worldSeed, region, Versions.Get(region), _settings);
                AddBundle(bundle);
            }

            return bundle;
        }

        /// <summary>
        /// True while any of a region is built or wanted: then it must not be rebuilt, because
        /// what stands would no longer match its data.
        /// </summary>
        public bool IsInUse(Vector2Int region)
        {
            if (_bundles.TryGetValue(region, out RegionBundle bundle) && bundle.FragmentCount > 0)
            {
                return true;
            }

            foreach (KeyValuePair<FragmentKey, Slot> pair in _slots)
            {
                if (pair.Key.Region == region)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Lets go of what is kept of a region whose version has just been raised, so that it is
        /// generated anew at the new version when the viewer comes near. A region still in use
        /// (<see cref="IsInUse"/>) is left alone. A generation already under way at the old
        /// version is dropped when it comes back.
        /// </summary>
        /// <returns>True when nothing of the old version is kept any more.</returns>
        public bool ForgetRebuilt(Vector2Int region)
        {
            if (IsInUse(region))
            {
                return false;
            }

            if (_bundles.TryGetValue(region, out RegionBundle bundle))
            {
                _bundles.Remove(region);
                RegionRemoved?.Invoke(bundle);
            }

            return true;
        }

        /// <summary>True when every fragment within <paramref name="radius"/> of the viewer is complete.</summary>
        public bool IsCompleteWithin(float radius)
        {
            if (!_hasViewer)
            {
                return false;
            }

            for (int i = 0; i < _wanted.Count; i++)
            {
                if (StreamingPlanner.Distance(_grid, _viewer, _wanted[i]) <= radius && !IsLoaded(_wanted[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Tells the streamer where the viewer is. Works out which fragments are wanted, asks
        /// for the missing ones, releases those that fell behind and has regions generated
        /// ahead of need.
        /// </summary>
        /// <param name="allowUrgent">Build a missing fragment under the viewer's feet at once.</param>
        public void SetViewer(in StreamingPlanner.Viewer viewer, bool allowUrgent = true)
        {
            SetViewers(viewer, null, allowUrgent);
        }

        /// <summary>
        /// Like <see cref="SetViewer"/>, with the other players of a co-op game as extra viewers
        /// (<c>docs/multiplayer.md</c>): what any of them needs is loaded once, and only what is
        /// far from all of them is released. Only the primary viewer (the local player) builds
        /// fragments at once under its feet. Null or empty <paramref name="others"/> is single player.
        /// </summary>
        public void SetViewers(in StreamingPlanner.Viewer viewer, IReadOnlyList<StreamingPlanner.Viewer> others, bool allowUrgent = true)
        {
            _viewer = viewer;
            _hasViewer = true;
            _others.Clear();
            if (others != null)
            {
                for (int i = 0; i < others.Count; i++)
                {
                    _others.Add(others[i]);
                }
            }

            lock (_gate)
            {
                _workerViewer = viewer;
                _workerOthers.Clear();
                _workerOthers.AddRange(_others);
            }

            RequestRegions(viewer);
            for (int o = 0; o < _others.Count; o++)
            {
                RequestRegions(_others[o]);
            }

            StreamingPlanner.CollectWantedByAll(_grid, viewer, _others, LoadRadius, _wanted, _otherWanted, _wantedSet);

            for (int i = 0; i < _wanted.Count; i++)
            {
                FragmentKey key = _wanted[i];
                float priority = _others.Count == 0
                    ? StreamingPlanner.Priority(_grid, viewer, key)
                    : StreamingPlanner.NearestPriority(_grid, viewer, _others, key);
                if (_slots.TryGetValue(key, out Slot slot))
                {
                    slot.Priority = priority;
                    if (slot.State == State.Loaded)
                    {
                        continue;
                    }
                }
                else if (!Synchronous)
                {
                    Request(key, priority);
                }

                if (Synchronous)
                {
                    LoadNow(key);
                }
                else if (allowUrgent && StreamingPlanner.Distance(_grid, viewer, key) <= UrgentDistance)
                {
                    UrgentCount++;
                    LoadNow(key);
                }
            }

            _toUnload.Clear();
            foreach (KeyValuePair<FragmentKey, Slot> pair in _slots)
            {
                if (StreamingPlanner.Distance(_grid, viewer, pair.Key) > UnloadRadius && FarFromOthers(pair.Key))
                {
                    _toUnload.Add(pair.Key);
                }
            }

            for (int i = 0; i < _toUnload.Count; i++)
            {
                Unload(_toUnload[i]);
            }

            ForgetRegions(viewer);
        }

        // Co-op: a fragment or region the primary viewer no longer needs stays while another player is near it.
        private bool FarFromOthers(FragmentKey key)
        {
            return _others.Count == 0 || StreamingPlanner.NearestDistance(_grid, _others[0], _others, key) > UnloadRadius;
        }

        private bool RegionFarFromOthers(Vector2Int region)
        {
            return _others.Count == 0 || StreamingPlanner.NearestRegionDistance(_grid, _others[0], _others, region) > RegionForgetRadius;
        }

        // Worker thread, under _gate: the nearest any viewer is to a region.
        private float WorkerRegionDistance(Vector2Int region)
        {
            return StreamingPlanner.NearestRegionDistance(_grid, _workerViewer, _workerOthers, region);
        }

        /// <summary>How many extra (co-op) viewers the last plan used.</summary>
        public int OtherViewerCount => _others.Count;

        private static double MillisecondsSince(long timestamp)
        {
            return (Stopwatch.GetTimestamp() - timestamp) * 1000.0 / Stopwatch.Frequency;
        }

        /// <summary>
        /// Main-thread share of the streaming: takes finished work from the worker thread
        /// until <paramref name="budgetMilliseconds"/> have passed (at least one piece).
        /// </summary>
        /// <returns>How many pieces of finished work were taken.</returns>
        public int Pump(double budgetMilliseconds)
        {
            long started = Stopwatch.GetTimestamp(); // a Stopwatch object here would be garbage every frame
            int taken = 0;
            ReportWorkerErrors();
            TakeRegions();
            QueueWaiting();

            while (true)
            {
                Slot slot = null;
                bool baked = false;
                lock (_gate)
                {
                    if (_doneBakes.Count > 0)
                    {
                        slot = _doneBakes.Dequeue();
                        baked = true;
                    }
                    else if (_doneFills.Count > 0)
                    {
                        slot = _doneFills.Dequeue();
                        _filledWaiting--;
                        Monitor.PulseAll(_gate);
                    }
                }

                if (slot == null)
                {
                    break;
                }

                taken++;
                if (baked)
                {
                    FinishBake(slot);
                }
                else
                {
                    ApplyFill(slot);
                }

                if (MillisecondsSince(started) >= budgetMilliseconds)
                {
                    break;
                }
            }

            double spent = MillisecondsSince(started);
            PumpMilliseconds += spent;
            LongestPumpMilliseconds = Math.Max(LongestPumpMilliseconds, spent);
            return taken;
        }

        /// <summary>
        /// Blocks until the worker thread has finished something for <see cref="Pump"/> to
        /// take, or the time is up. Only for loading screens; the game never waits.
        /// </summary>
        public void WaitForWork(int timeoutMilliseconds)
        {
            lock (_gate)
            {
                if (_doneBakes.Count == 0 && _doneFills.Count == 0 && _doneRegions.Count == 0)
                {
                    Monitor.Wait(_gate, timeoutMilliseconds);
                }
            }
        }

        /// <summary>Starts the wait and pump statistics afresh, for instance once the world is ready.</summary>
        public void ResetStatistics()
        {
            TotalWaitSeconds = 0d;
            LongestWaitSeconds = 0d;
            lock (_gate)
            {
                _workerFillTicks = 0;
                _workerBakeTicks = 0;
                _workerFills = 0;
                _workerBakes = 0;
            }

            PumpMilliseconds = 0d;
            LongestPumpMilliseconds = 0d;
            UploadMilliseconds = 0d;
            ColliderMilliseconds = 0d;
            DecorationMilliseconds = 0d;
            MeasuredLoadCount = 0;
        }

        /// <summary>
        /// Builds a fragment completely on the calling thread, whatever state it was in, and
        /// returns it. The price is a few milliseconds; the game pays it only for a fragment
        /// the viewer is about to step on.
        /// </summary>
        public MazeFragment LoadNow(FragmentKey key)
        {
            if (_slots.TryGetValue(key, out Slot existing))
            {
                if (existing.State == State.Loaded)
                {
                    return existing.Fragment;
                }

                Unload(key);
            }

            RegionBundle bundle = GetBundleNow(key.Region);
            var slot = new Slot
            {
                Key = key,
                Bundle = bundle,
                RequestedAt = Now(),
            };

            _slots.Add(key, slot);
            bundle.FragmentCount++;

            bundle.MainBuilder.Fill(key.Fragment.x, key.Fragment.y, _mainData);
            MazeFragment fragment = RentFragment();
            fragment.Bind(bundle.Region, key, FragmentPosition(key), _mainData, LandMaterials);
            slot.Fragment = fragment;
            Complete(slot);
            return fragment;
        }

        /// <summary>Lets a fragment go, whatever state it is in.</summary>
        public void Unload(FragmentKey key)
        {
            if (!_slots.TryGetValue(key, out Slot slot))
            {
                return;
            }

            _slots.Remove(key);
            if (slot.Bundle != null)
            {
                slot.Bundle.FragmentCount--;
            }

            switch (slot.State)
            {
                case State.WaitingForRegion:
                    _waitingForRegion.Remove(slot);
                    break;
                case State.Queued:
                    lock (_gate)
                    {
                        // Still in the queue: simply taken out. Otherwise the worker has it or
                        // has finished it; it is dropped when it comes back.
                        if (!_fillJobs.Remove(slot))
                        {
                            slot.Cancelled = true;
                        }
                    }

                    break;
                case State.Baking:
                    // The worker is reading the meshes; the object is recycled when it is done.
                    slot.Cancelled = true;
                    slot.Fragment.gameObject.SetActive(false);
                    break;
                case State.Loaded:
                    Release(slot);
                    break;
            }
        }

        /// <summary>Lets every fragment go.</summary>
        public void UnloadAll()
        {
            _toUnload.Clear();
            foreach (KeyValuePair<FragmentKey, Slot> pair in _slots)
            {
                _toUnload.Add(pair.Key);
            }

            for (int i = 0; i < _toUnload.Count; i++)
            {
                Unload(_toUnload[i]);
            }
        }

        /// <summary>Returns the fragment objects that were kept aside under <see cref="HoldReleased"/> to the pool.</summary>
        public void ReleaseHeld()
        {
            for (int i = 0; i < _heldFragments.Count; i++)
            {
                _freeFragments.Push(_heldFragments[i]);
            }

            _heldFragments.Clear();
        }

        /// <summary>
        /// Makes another region the origin: every fragment object moves by the same whole
        /// number of region pitches. Returns the offset by which the world has moved.
        /// </summary>
        public Vector3 Shift(Vector2Int newOrigin)
        {
            Vector3 before = RegionPosition(Vector2Int.zero);
            OriginRegion = newOrigin;
            Vector3 offset = RegionPosition(Vector2Int.zero) - before;

            foreach (KeyValuePair<FragmentKey, Slot> pair in _slots)
            {
                if (pair.Value.Fragment != null)
                {
                    pair.Value.Fragment.transform.localPosition = FragmentPosition(pair.Key);
                }
            }

            foreach (KeyValuePair<Vector2Int, RegionBundle> pair in _bundles)
            {
                pair.Value.Region.WorldOrigin = RegionPosition(pair.Key);
            }

            return offset;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            lock (_gate)
            {
                _cancel = true;
                _regionJobs.Clear();
                _fillJobs.Clear();
                Monitor.PulseAll(_gate);
            }

            // The fragment objects die with the root object; their meshes are let go here,
            // because in the Editor outside Play Mode nobody else would.
            Thread worker = _thread;
            if (worker != null && worker.IsAlive)
            {
                worker.Join(2000);
            }

            for (int i = 0; i < _allFragments.Count; i++)
            {
                if (_allFragments[i] != null)
                {
                    _allFragments[i].DestroyMeshes();
                }
            }

            _allFragments.Clear();
        }

        // ---- Regions ----

        private void RequestRegions(in StreamingPlanner.Viewer viewer)
        {
            StreamingPlanner.CollectRegions(_grid, viewer, RegionRadius, _regionScratch);
            for (int i = 0; i < _regionScratch.Count; i++)
            {
                Vector2Int region = _regionScratch[i];
                if (_bundles.ContainsKey(region) || _requestedRegions.Contains(region))
                {
                    continue;
                }

                if (Synchronous)
                {
                    GetBundleNow(region);
                    continue;
                }

                _requestedRegions.Add(region);
                lock (_gate)
                {
                    _regionJobs.Add(region);
                    WakeWorker();
                }
            }
        }

        private void ForgetRegions(in StreamingPlanner.Viewer viewer)
        {
            _regionScratch.Clear();
            foreach (KeyValuePair<Vector2Int, RegionBundle> pair in _bundles)
            {
                if (pair.Value.FragmentCount > 0)
                {
                    continue;
                }

                if (StreamingPlanner.RegionDistance(_grid, viewer, pair.Key) > RegionForgetRadius && RegionFarFromOthers(pair.Key))
                {
                    _regionScratch.Add(pair.Key);
                }
            }

            for (int i = 0; i < _regionScratch.Count; i++)
            {
                RegionBundle forgotten = _bundles[_regionScratch[i]];
                _bundles.Remove(_regionScratch[i]);
                RegionRemoved?.Invoke(forgotten);
            }
        }

        private void TakeRegions()
        {
            while (true)
            {
                RegionBundle bundle;
                lock (_gate)
                {
                    if (_doneRegions.Count == 0)
                    {
                        return;
                    }

                    bundle = _doneRegions.Dequeue();
                }

                _requestedRegions.Remove(bundle.Coordinates);
                RegionMilliseconds += bundle.GenerationMilliseconds;
                if (bundle.Version != Versions.Get(bundle.Coordinates))
                {
                    // Made before the Shift rebuilt the region; asked for again if still wanted.
                    continue;
                }

                if (!_bundles.ContainsKey(bundle.Coordinates))
                {
                    AddBundle(bundle);
                }
            }
        }

        private void AddBundle(RegionBundle bundle)
        {
            bundle.Region.WorldOrigin = RegionPosition(bundle.Coordinates);
            Versions.Touch(bundle.Coordinates);
            _bundles.Add(bundle.Coordinates, bundle);
            RegionsGenerated++;
            RegionAdded?.Invoke(bundle);
        }

        // ---- Fragments ----

        private void Request(FragmentKey key, float priority)
        {
            var slot = new Slot
            {
                Key = key,
                Priority = priority,
                RequestedAt = Now(),
                State = State.WaitingForRegion,
            };

            _slots.Add(key, slot);
            if (_bundles.TryGetValue(key.Region, out RegionBundle bundle))
            {
                Queue(slot, bundle);
            }
            else
            {
                _waitingForRegion.Add(slot);
            }
        }

        private void Queue(Slot slot, RegionBundle bundle)
        {
            slot.Bundle = bundle;
            slot.State = State.Queued;
            bundle.FragmentCount++;
            lock (_gate)
            {
                _fillJobs.Add(slot);
                WakeWorker();
            }
        }

        private void QueueWaiting()
        {
            for (int i = _waitingForRegion.Count - 1; i >= 0; i--)
            {
                Slot slot = _waitingForRegion[i];
                if (_bundles.TryGetValue(slot.Key.Region, out RegionBundle bundle))
                {
                    _waitingForRegion.RemoveAt(i);
                    Queue(slot, bundle);
                }
            }
        }

        // The vertex arrays of a fragment are ready: they become meshes, which then go back to
        // the worker to have their colliders baked.
        private void ApplyFill(Slot slot)
        {
            FragmentMeshData data = slot.Data;
            slot.Data = null;
            try
            {
                if (slot.Error != null)
                {
                    Debug.LogException(slot.Error);
                    if (!slot.Cancelled)
                    {
                        Unload(slot.Key);
                    }

                    return;
                }

                if (slot.Cancelled)
                {
                    return;
                }

                _stepWatch.Restart();
                MazeFragment fragment = RentFragment();
                fragment.Bind(slot.Bundle.Region, slot.Key, FragmentPosition(slot.Key), data, LandMaterials);
                UploadMilliseconds += _stepWatch.Elapsed.TotalMilliseconds;
                slot.Fragment = fragment;
                slot.WallsMeshId = fragment.HasWalls ? fragment.WallsMesh.GetInstanceID() : 0;
                slot.GroundMeshId = fragment.HasGround ? fragment.GroundMesh.GetInstanceID() : 0;
                slot.State = State.Baking;
                lock (_gate)
                {
                    _bakeJobs.Enqueue(slot);
                    WakeWorker();
                }
            }
            finally
            {
                lock (_gate)
                {
                    _freeData.Push(data);
                }
            }
        }

        private void FinishBake(Slot slot)
        {
            if (slot.Error != null)
            {
                // Without the bake the collider is simply cooked when it is attached.
                Debug.LogException(slot.Error);
                slot.Error = null;
            }

            if (slot.Cancelled)
            {
                slot.Fragment.Unbind();
                ReturnFragment(slot.Fragment);
                slot.Fragment = null;
                return;
            }

            Complete(slot);
        }

        private void Complete(Slot slot)
        {
            MazeFragment fragment = slot.Fragment;
            _stepWatch.Restart();
            fragment.AttachColliders();
            ColliderMilliseconds += _stepWatch.Elapsed.TotalMilliseconds;
            _stepWatch.Restart();
            slot.State = State.Loaded;
            _loaded.Add(fragment);
            TriangleCount += fragment.TriangleCount;
            VertexCount += fragment.VertexCount;
            LoadCount++;

            double waited = Now() - slot.RequestedAt;
            MeasuredLoadCount++;
            TotalWaitSeconds += waited;
            LongestWaitSeconds = Math.Max(LongestWaitSeconds, waited);

            if (FragmentDecorators.Count > 0)
            {
                FragmentDecorators.Decorate(new FragmentContext(slot.Bundle.Region, slot.Key.Fragment, fragment.transform, slot.Bundle.Dressing, Synchronous));
            }

            try
            {
                Loaded?.Invoke(fragment);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }

            DecorationMilliseconds += _stepWatch.Elapsed.TotalMilliseconds;
        }

        private void Release(Slot slot)
        {
            MazeFragment fragment = slot.Fragment;
            _stepWatch.Restart();
            try
            {
                Unloading?.Invoke(fragment);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }

            if (FragmentDecorators.Count > 0)
            {
                FragmentDecorators.Release(new FragmentContext(slot.Bundle.Region, slot.Key.Fragment, fragment.transform, slot.Bundle.Dressing, Synchronous));
            }

            _loaded.Remove(fragment);
            TriangleCount -= fragment.TriangleCount;
            VertexCount -= fragment.VertexCount;
            UnloadCount++;
            fragment.Unbind();
            ReturnFragment(fragment);
            slot.Fragment = null;
            DecorationMilliseconds += _stepWatch.Elapsed.TotalMilliseconds;
        }

        private MazeFragment RentFragment()
        {
            if (_freeFragments.Count > 0)
            {
                return _freeFragments.Pop();
            }

            CreatedFragmentCount++;
            MazeFragment fragment = MazeFragment.Create(_root, _wallMaterial, _groundMaterial);
            _allFragments.Add(fragment);
            return fragment;
        }

        private void ReturnFragment(MazeFragment fragment)
        {
            if (HoldReleased)
            {
                _heldFragments.Add(fragment);
            }
            else
            {
                _freeFragments.Push(fragment);
            }
        }

        private static double Now()
        {
            return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        }

        private void ReportWorkerErrors()
        {
            lock (_gate)
            {
                if (_workerErrors.Count == 0)
                {
                    return;
                }

                for (int i = 0; i < _workerErrors.Count; i++)
                {
                    Debug.LogException(_workerErrors[i]);
                }

                _workerErrors.Clear();
            }
        }

        // ---- Worker thread ----

        // Call with the gate held.
        private void WakeWorker()
        {
            if (_thread == null && !_cancel)
            {
                _thread = new Thread(Work)
                {
                    Name = "World Streaming",
                    IsBackground = true,
                    Priority = System.Threading.ThreadPriority.BelowNormal,
                };
                _thread.Start();
            }

            Monitor.PulseAll(_gate);
        }

        // Never touches a Unity object, except to bake colliders of meshes the main thread has
        // promised to leave alone meanwhile.
        private void Work()
        {
            while (true)
            {
                Slot bake = null;
                Slot fill = null;
                Vector2Int region = default;
                lock (_gate)
                {
                    while (true)
                    {
                        if (_cancel)
                        {
                            return;
                        }

                        if (_bakeJobs.Count > 0)
                        {
                            bake = _bakeJobs.Dequeue();
                            break;
                        }

                        // Whatever is nearest to the viewer comes first, be it a region
                        // to generate or a fragment to fill.
                        int nearestRegion = -1;
                        float regionDistance = float.MaxValue;
                        for (int i = 0; i < _regionJobs.Count; i++)
                        {
                            float distance = WorkerRegionDistance(_regionJobs[i]);
                            if (distance < regionDistance)
                            {
                                regionDistance = distance;
                                nearestRegion = i;
                            }
                        }

                        // Do not run far ahead of the uploads: finished vertex arrays are large.
                        int nearestFill = -1;
                        float fillDistance = float.MaxValue;
                        if (_filledWaiting < MaxFilledWaiting)
                        {
                            for (int i = 0; i < _fillJobs.Count; i++)
                            {
                                float priority = _fillJobs[i].Priority;
                                if (priority < fillDistance)
                                {
                                    fillDistance = priority;
                                    nearestFill = i;
                                }
                            }
                        }

                        if (nearestRegion >= 0 && (nearestFill < 0 || regionDistance <= fillDistance + StreamingPlanner.AheadBonus))
                        {
                            region = _regionJobs[nearestRegion];
                            _regionJobs.RemoveAt(nearestRegion);
                            break;
                        }

                        if (nearestFill >= 0)
                        {
                            fill = _fillJobs[nearestFill];
                            _fillJobs.RemoveAt(nearestFill);
                            fill.Data = _freeData.Count > 0 ? _freeData.Pop() : new FragmentMeshData();
                            _filledWaiting++;
                            break;
                        }

                        // An idle worker goes away; the next job starts a new one.
                        if (!Monitor.Wait(_gate, IdleMilliseconds))
                        {
                            _thread = null;
                            return;
                        }
                    }
                }

                long started = Stopwatch.GetTimestamp();
                if (bake != null)
                {
                    try
                    {
                        if (!bake.Cancelled)
                        {
                            if (bake.WallsMeshId != 0)
                            {
                                Physics.BakeMesh(bake.WallsMeshId, false);
                            }

                            if (bake.GroundMeshId != 0)
                            {
                                Physics.BakeMesh(bake.GroundMeshId, false);
                            }
                        }
                    }
                    catch (Exception exception)
                    {
                        bake.Error = exception;
                    }

                    lock (_gate)
                    {
                        _workerBakeTicks += Stopwatch.GetTimestamp() - started;
                        _workerBakes++;
                        _doneBakes.Enqueue(bake);
                        Monitor.PulseAll(_gate);
                    }
                }
                else if (fill != null)
                {
                    try
                    {
                        if (!fill.Cancelled)
                        {
                            fill.Bundle.WorkerBuilder.Fill(fill.Key.Fragment.x, fill.Key.Fragment.y, fill.Data);
                        }
                    }
                    catch (Exception exception)
                    {
                        fill.Error = exception;
                    }

                    lock (_gate)
                    {
                        _workerFillTicks += Stopwatch.GetTimestamp() - started;
                        _workerFills++;
                        _doneFills.Enqueue(fill);
                        Monitor.PulseAll(_gate);
                    }
                }
                else
                {
                    try
                    {
                        RegionBundle bundle = RegionBundle.Generate(_worldSeed, region, Versions.Get(region), _settings);
                        lock (_gate)
                        {
                            _doneRegions.Enqueue(bundle);
                            Monitor.PulseAll(_gate);
                        }
                    }
                    catch (Exception exception)
                    {
                        lock (_gate)
                        {
                            _workerErrors.Add(exception);
                        }
                    }
                }
            }
        }
    }
}
