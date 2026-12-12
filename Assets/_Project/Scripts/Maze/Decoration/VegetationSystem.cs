using LabyrinthOfEndless.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Plants the world. Fragments are handed over by <see cref="VegetationDecorator"/> as the
    /// world loads them; a worker thread plans their vegetation and fills the vertex arrays,
    /// nearest to the camera first, and the main thread uploads the finished meshes a few
    /// milliseconds per frame. The world never waits for its plants: they appear around the
    /// player within moments.
    /// <para>
    /// When the world releases a fragment, <see cref="Release"/> takes its plants back: the
    /// objects return to a pool and are filled again for the next fragment that loads.
    /// </para>
    /// <para>
    /// Sits on the world object, so a scene reload destroys it together with the world and
    /// the next world gets a new one. It also keeps the wind running and switches off the
    /// vegetation of fragments beyond the distance at which their cards have all faded.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VegetationSystem : MonoBehaviour
    {
        private const double UploadBudgetMilliseconds = 2d;
        private const int MaxFinishedWaiting = 4;
        private const int MaxPlanners = 6;
        private const string PartObjectName = "Vegetation";
        private const string PoolObjectName = "Vegetation Pool";

        private static readonly int s_fadeEndId = Shader.PropertyToID("_FadeEnd");
        private static bool s_missingMaterialsLogged;

        private readonly object _gate = new object();
        private readonly List<Job> _pending = new List<Job>(64);
        private readonly Queue<Job> _finished = new Queue<Job>(8);
        private readonly Stack<FoliageMeshData> _buffers = new Stack<FoliageMeshData>(12);
        private readonly Dictionary<Transform, Job> _jobs = new Dictionary<Transform, Job>(64);
        private readonly Dictionary<Transform, FragmentVegetation> _byRoot = new Dictionary<Transform, FragmentVegetation>(64);
        private readonly List<FragmentVegetation> _built = new List<FragmentVegetation>(64);
        private readonly Stack<FragmentVegetation> _free = new Stack<FragmentVegetation>(16);

        private FoliageVisualSettings _materials;
        private LandFoliageMaterials _landMaterials;
        private VegetationSettings _settings;
        private Transform _poolRoot;
        private Thread _worker;
        private bool _workerRunning;
        private bool _cancel;
        private Vector3 _focus;
        private bool _loggedComplete;
        private double _startTime;
        private float _ivyRange;
        private float _grassRange;
        private float _fernRange;
        private float _reedRange;

        private sealed class Job
        {
            public RegionData Region;
            public Vector2Int Coordinates;
            public Transform Root;
            public Vector3 Origin;
            public Vector3 Centre;
            public FoliageMeshData Ivy;
            public FoliageMeshData Grass;
            public FoliageMeshData Ferns;
            public FoliageMeshData Reeds;
            public double Milliseconds;
            public Exception Error;
            public volatile bool Cancelled;
        }

        /// <summary>The vegetation of the world that exists right now, or null.</summary>
        public static VegetationSystem Instance { get; private set; }

        /// <summary>Set to false before the world starts to build a bare world, for comparisons.</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>Set before the world starts to plant with other settings. Null means the defaults.</summary>
        public static VegetationSettings SettingsOverride { get; set; }

        /// <summary>
        /// Whether ivy casts shadows; grass and ferns never do. Read when a fragment's meshes
        /// are created.
        /// </summary>
        public static bool IvyCastsShadows { get; set; } = true;

        /// <summary>The fragments that carry plants right now.</summary>
        public IReadOnlyList<FragmentVegetation> Fragments => _built;

        /// <summary>True when every fragment handed over so far has its plants.</summary>
        public bool IsComplete => EnqueuedCount > 0 && _jobs.Count == 0;

        /// <summary>Fragments handed over since the world started.</summary>
        public int EnqueuedCount { get; private set; }

        /// <summary>Fragments still waiting for their plants.</summary>
        public int PendingCount => _jobs.Count;

        /// <summary>Vegetation objects waiting in the pool for the next fragment.</summary>
        public int PooledCount => _free.Count;

        /// <summary>Vegetation objects ever created; stays flat once the pool has filled.</summary>
        public int CreatedCount { get; private set; }

        public int IvyTriangles { get; private set; }

        public int GrassTriangles { get; private set; }

        public int FernTriangles { get; private set; }

        public int ReedTriangles { get; private set; }

        public int TriangleCount => IvyTriangles + GrassTriangles + FernTriangles + ReedTriangles;

        public int VertexCount { get; private set; }

        /// <summary>Time the worker thread spent planning and filling vertex arrays.</summary>
        public double WorkerMilliseconds { get; private set; }

        /// <summary>Time the main thread spent creating objects and uploading meshes, all frames together.</summary>
        public double UploadMilliseconds { get; private set; }

        /// <summary>The most the main thread spent on vegetation in a single frame.</summary>
        public double LongestUploadMilliseconds { get; private set; }

        /// <summary>Starts the timing statistics afresh.</summary>
        public void ResetStatistics()
        {
            UploadMilliseconds = 0d;
            LongestUploadMilliseconds = 0d;
            WorkerMilliseconds = 0d;
        }

        /// <summary>Seconds from the first fragment handed over until the queue first ran empty; 0 until then.</summary>
        public double SecondsToComplete { get; private set; }

        /// <summary>
        /// The vegetation system of a world object, created on first use together with the
        /// wind. Null when vegetation is switched off or its materials are missing.
        /// </summary>
        internal static VegetationSystem GetOrCreate(GameObject world)
        {
            if (!Enabled)
            {
                return null;
            }

            if (Instance != null && Instance.gameObject == world)
            {
                return Instance;
            }

            FoliageVisualSettings materials = Resources.Load<FoliageVisualSettings>(FoliageVisualSettings.ResourcePath);
            if (materials == null || !materials.IsComplete)
            {
                if (!s_missingMaterialsLogged)
                {
                    s_missingMaterialsLogged = true;
                    Debug.Log($"[Vegetation] No complete '{FoliageVisualSettings.ResourcePath}' asset in Resources: nothing is planted. Run Tools/Labyrinth/Build Foliage Materials.");
                }

                return null;
            }

            var system = world.AddComponent<VegetationSystem>();
            system._materials = materials;
            system._landMaterials = new LandFoliageMaterials(materials);
            system._settings = SettingsOverride ?? VegetationSettings.Default;
            system._ivyRange = materials.IvyMaterial.GetFloat(s_fadeEndId);
            system._grassRange = materials.GrassMaterial.GetFloat(s_fadeEndId);
            system._fernRange = materials.FernMaterial.GetFloat(s_fadeEndId);
            system._reedRange = materials.ReedMaterial != null ? materials.ReedMaterial.GetFloat(s_fadeEndId) : 0f;
            system._focus = world.transform.position;

            var pool = new GameObject(PoolObjectName);
            pool.transform.SetParent(world.transform, false);
            pool.SetActive(false);
            system._poolRoot = pool.transform;

            if (Application.isPlaying && world.GetComponent<WorldWindDriver>() == null)
            {
                world.AddComponent<WorldWindDriver>();
            }

            Instance = system;
            return system;
        }

        /// <summary>Tells the system where the viewer is until a camera exists. Main thread only.</summary>
        internal void SetFocus(Vector3 focus)
        {
            lock (_gate)
            {
                _focus = focus;
            }
        }

        /// <summary>Queues a fragment for planting. Main thread only.</summary>
        internal void Enqueue(RegionData region, Vector2Int coordinates, Transform root)
        {
            if (root == null || _jobs.ContainsKey(root) || _byRoot.ContainsKey(root))
            {
                return;
            }

            Job job = NewJob(region, coordinates, root);
            if (EnqueuedCount == 0)
            {
                _startTime = Time.realtimeSinceStartupAsDouble;
            }

            EnqueuedCount++;
            _jobs.Add(root, job);

            lock (_gate)
            {
                _pending.Add(job);
                if (!_workerRunning && !_cancel)
                {
                    _workerRunning = true;
                    _worker = new Thread(Work)
                    {
                        Name = "Vegetation",
                        IsBackground = true,
                        Priority = System.Threading.ThreadPriority.BelowNormal,
                    };
                    _worker.Start();
                }
            }
        }

        /// <summary>
        /// Plans and builds the plants of a fragment at once, on the calling thread. For tests
        /// and tools; the game uses <see cref="Enqueue"/>.
        /// </summary>
        internal FragmentVegetation BuildNow(RegionData region, Vector2Int coordinates, Transform root)
        {
            Release(root);
            Job job = NewJob(region, coordinates, root);
            EnqueuedCount++;
            lock (_gate)
            {
                job.Ivy = Rent();
                job.Grass = Rent();
                job.Ferns = Rent();
                job.Reeds = Rent();
            }

            var planner = new VegetationPlanner(region, _settings);
            var builder = new VegetationMeshBuilder(_settings);
            builder.Build(planner.Plan(coordinates.x, coordinates.y), job.Origin, job.Ivy, job.Grass, job.Ferns, job.Reeds);
            _jobs.Add(root, job);
            Finish(job);
            _byRoot.TryGetValue(root, out FragmentVegetation vegetation);
            return vegetation;
        }

        /// <summary>
        /// Takes back the plants of a fragment that is being released, or cancels them if they
        /// are still being made. The objects return to the pool. Main thread only.
        /// </summary>
        internal void Release(Transform root)
        {
            if (root == null)
            {
                return;
            }

            if (_jobs.TryGetValue(root, out Job job))
            {
                job.Cancelled = true;
                _jobs.Remove(root);
                lock (_gate)
                {
                    _pending.Remove(job);
                }
            }

            if (_byRoot.TryGetValue(root, out FragmentVegetation vegetation))
            {
                _byRoot.Remove(root);
                _built.Remove(vegetation);
                IvyTriangles -= vegetation.IvyTriangles;
                GrassTriangles -= vegetation.GrassTriangles;
                FernTriangles -= vegetation.FernTriangles;
                ReedTriangles -= vegetation.ReedTriangles;
                VertexCount -= vegetation.VertexCount;
                vegetation.Unbind();
                vegetation.transform.SetParent(_poolRoot, false);
                _free.Push(vegetation);
            }
        }

        /// <summary>The world has moved by <paramref name="offset"/>; queued work follows.</summary>
        internal void Shift(Vector3 offset)
        {
            lock (_gate)
            {
                _focus += offset;
                for (int i = 0; i < _pending.Count; i++)
                {
                    _pending[i].Centre += offset;
                }
            }
        }

        private static Job NewJob(RegionData region, Vector2Int coordinates, Transform root)
        {
            return new Job
            {
                Region = region,
                Coordinates = coordinates,
                Root = root,
                Origin = region.GetFragmentOrigin(coordinates.x, coordinates.y),
                Centre = root.position + new Vector3(MazeMetrics.FragmentSize * 0.5f, 0f, MazeMetrics.FragmentSize * 0.5f),
            };
        }

        // Worker thread: plans and fills vertex arrays; never touches a Unity object.
        private void Work()
        {
            var planners = new Dictionary<RegionData, VegetationPlanner>(MaxPlanners);
            var builder = new VegetationMeshBuilder(_settings);
            var plan = new FragmentVegetationPlan();

            while (true)
            {
                Job job;
                lock (_gate)
                {
                    // Do not run far ahead of the uploads: finished vertex arrays are large.
                    while (!_cancel && _finished.Count >= MaxFinishedWaiting)
                    {
                        Monitor.Wait(_gate, 50);
                    }

                    if (_cancel || _pending.Count == 0)
                    {
                        _workerRunning = false;
                        return;
                    }

                    int nearest = 0;
                    float nearestDistance = float.MaxValue;
                    for (int i = 0; i < _pending.Count; i++)
                    {
                        float distance = (_pending[i].Centre - _focus).sqrMagnitude;
                        if (distance < nearestDistance)
                        {
                            nearestDistance = distance;
                            nearest = i;
                        }
                    }

                    job = _pending[nearest];
                    _pending.RemoveAt(nearest);
                    job.Ivy = Rent();
                    job.Grass = Rent();
                    job.Ferns = Rent();
                    job.Reeds = Rent();
                }

                var watch = Stopwatch.StartNew();
                try
                {
                    if (!job.Cancelled)
                    {
                        if (!planners.TryGetValue(job.Region, out VegetationPlanner planner))
                        {
                            // Regions come and go as the player walks; keep only the recent ones.
                            if (planners.Count >= MaxPlanners)
                            {
                                planners.Clear();
                            }

                            planner = new VegetationPlanner(job.Region, _settings);
                            planners.Add(job.Region, planner);
                        }

                        planner.Plan(job.Coordinates.x, job.Coordinates.y, plan);
                        builder.Build(plan, job.Origin, job.Ivy, job.Grass, job.Ferns, job.Reeds);
                    }
                }
                catch (Exception exception)
                {
                    job.Error = exception;
                }

                job.Milliseconds = watch.Elapsed.TotalMilliseconds;
                lock (_gate)
                {
                    _finished.Enqueue(job);
                }
            }
        }

        // Call with the gate held.
        private FoliageMeshData Rent()
        {
            return _buffers.Count > 0 ? _buffers.Pop() : new FoliageMeshData();
        }

        /// <summary>Main-thread time the vegetation took in the last frame.</summary>
        public double LastFrameMilliseconds { get; private set; }

        private void Update()
        {
            long started = Stopwatch.GetTimestamp();
            Tick();
            LastFrameMilliseconds = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
        }

        private static double MillisecondsSince(long timestamp)
        {
            return (Stopwatch.GetTimestamp() - timestamp) * 1000.0 / Stopwatch.Frequency;
        }

        private void Tick()
        {
            Camera viewer = Camera.main;
            Vector3 focus = viewer != null ? viewer.transform.position : _focus;

            long started = Stopwatch.GetTimestamp(); // a Stopwatch object here would be garbage every frame
            bool uploaded = false;
            while (true)
            {
                Job job;
                lock (_gate)
                {
                    _focus = focus;
                    if (_finished.Count == 0)
                    {
                        break;
                    }

                    job = _finished.Dequeue();
                    Monitor.PulseAll(_gate);
                }

                Finish(job);
                uploaded = true;
                if (MillisecondsSince(started) >= UploadBudgetMilliseconds)
                {
                    break;
                }
            }

            if (uploaded)
            {
                double spent = MillisecondsSince(started);
                UploadMilliseconds += spent;
                LongestUploadMilliseconds = Math.Max(LongestUploadMilliseconds, spent);

                if (IsComplete && !_loggedComplete)
                {
                    _loggedComplete = true;
                    SecondsToComplete = Time.realtimeSinceStartupAsDouble - _startTime;
                    Debug.Log(string.Format(
                        CultureInfo.InvariantCulture,
                        "[Vegetation] The first {0} fragments were planted {1:F2} s after the first was queued: {2} triangles ({3} ivy, {4} grass, {5} fern), {6} vertices; worker thread {7:F0} ms, main thread {8:F0} ms in all, at most {9:F1} ms in one frame.",
                        _built.Count, SecondsToComplete, TriangleCount, IvyTriangles, GrassTriangles, FernTriangles, VertexCount,
                        WorkerMilliseconds, UploadMilliseconds, LongestUploadMilliseconds));
                }
            }

            if (viewer != null)
            {
                CullByDistance(focus);
            }
        }

        // Main thread: the vertex arrays of one fragment become meshes and renderers.
        private void Finish(Job job)
        {
            WorkerMilliseconds += job.Milliseconds;
            bool wanted = !job.Cancelled && job.Root != null;
            if (wanted)
            {
                _jobs.Remove(job.Root);
            }

            try
            {
                if (job.Error != null)
                {
                    Debug.LogException(job.Error);
                }
                else if (wanted && !(job.Ivy.IsEmpty && job.Grass.IsEmpty && job.Ferns.IsEmpty && job.Reeds.IsEmpty))
                {
                    FragmentVegetation vegetation;
                    if (_free.Count > 0)
                    {
                        vegetation = _free.Pop();
                    }
                    else
                    {
                        vegetation = new GameObject(PartObjectName).AddComponent<FragmentVegetation>();
                        CreatedCount++;
                    }

                    vegetation.transform.SetParent(job.Root, false);
                    LandKind land = job.Region.Land;
                    vegetation.Bind(job.Coordinates, job.Ivy, job.Grass, job.Ferns, job.Reeds,
                        _landMaterials.Get(land, 0), _landMaterials.Get(land, 1), _landMaterials.Get(land, 2), _landMaterials.Get(land, 3), IvyCastsShadows);

                    _byRoot.Add(job.Root, vegetation);
                    _built.Add(vegetation);
                    IvyTriangles += vegetation.IvyTriangles;
                    GrassTriangles += vegetation.GrassTriangles;
                    FernTriangles += vegetation.FernTriangles;
                    ReedTriangles += vegetation.ReedTriangles;
                    VertexCount += vegetation.VertexCount;
                }
            }
            catch (Exception exception)
            {
                // One fragment without plants is better than a world without any.
                Debug.LogException(exception);
            }

            lock (_gate)
            {
                _buffers.Push(job.Ivy);
                _buffers.Push(job.Grass);
                _buffers.Push(job.Ferns);
                _buffers.Push(job.Reeds);
            }
        }

        // Beyond the distance at which the shader has dissolved every card of a kind, the
        // renderer of that kind is switched off, so it costs neither culling nor vertices.
        private void CullByDistance(Vector3 viewer)
        {
            for (int i = _built.Count - 1; i >= 0; i--)
            {
                FragmentVegetation vegetation = _built[i];
                float distance = Mathf.Sqrt(vegetation.WorldBounds.SqrDistance(viewer));
                SetVisible(vegetation.IvyRenderer, distance < _ivyRange);
                SetVisible(vegetation.GrassRenderer, distance < _grassRange);
                SetVisible(vegetation.FernRenderer, distance < _fernRange);
                SetVisible(vegetation.ReedRenderer, distance < _reedRange);
            }
        }

        private static void SetVisible(MeshRenderer part, bool visible)
        {
            if (part != null && part.enabled != visible)
            {
                part.enabled = visible;
            }
        }

        private void OnDestroy()
        {
            lock (_gate)
            {
                _cancel = true;
                _pending.Clear();
                Monitor.PulseAll(_gate);
            }

            if (Instance == this)
            {
                Instance = null;
            }

            _landMaterials?.Release();
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            s_missingMaterialsLogged = false;
        }
    }
}
