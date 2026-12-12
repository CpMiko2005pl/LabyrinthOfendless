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
    /// Plants the world. Fragments are handed over by <see cref="VegetationDecorator"/> while
    /// the world is built; a worker thread plans their vegetation and fills the vertex
    /// arrays, nearest to the camera (or the spawn point) first, and the main thread uploads
    /// the finished meshes a few milliseconds per frame. The world never waits for its
    /// plants: they appear around the player within the first moments of the game.
    /// <para>
    /// Sits on the world object, so a scene reload destroys it together with the world and
    /// the next world gets a new one. It also keeps the wind running and switches off the
    /// vegetation of fragments beyond the distance at which their cards have all faded.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VegetationSystem : MonoBehaviour
    {
        private const double UploadBudgetMilliseconds = 2.5d;
        private const int MaxFinishedWaiting = 4;
        private const string PartObjectName = "Vegetation";

        private static readonly int s_fadeEndId = Shader.PropertyToID("_FadeEnd");
        private static bool s_missingMaterialsLogged;

        private readonly object _gate = new object();
        private readonly List<Job> _pending = new List<Job>(64);
        private readonly Queue<Job> _finished = new Queue<Job>(8);
        private readonly Stack<FoliageMeshData> _pool = new Stack<FoliageMeshData>(12);
        private readonly List<FragmentVegetation> _built = new List<FragmentVegetation>(64);

        private FoliageVisualSettings _materials;
        private VegetationSettings _settings;
        private Thread _worker;
        private bool _workerRunning;
        private bool _cancel;
        private Vector3 _focus;
        private int _enqueued;
        private int _done;
        private double _startTime;
        private float _ivyRange;
        private float _grassRange;
        private float _fernRange;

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
            public double Milliseconds;
            public Exception Error;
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

        /// <summary>The fragments planted so far.</summary>
        public IReadOnlyList<FragmentVegetation> Fragments => _built;

        /// <summary>True once every fragment handed over so far has its plants.</summary>
        public bool IsComplete => _enqueued > 0 && _done == _enqueued;

        public int IvyTriangles { get; private set; }

        public int GrassTriangles { get; private set; }

        public int FernTriangles { get; private set; }

        public int TriangleCount => IvyTriangles + GrassTriangles + FernTriangles;

        public int VertexCount { get; private set; }

        /// <summary>Time the worker thread spent planning and filling vertex arrays.</summary>
        public double WorkerMilliseconds { get; private set; }

        /// <summary>Time the main thread spent creating objects and uploading meshes, all frames together.</summary>
        public double UploadMilliseconds { get; private set; }

        /// <summary>The most the main thread spent on vegetation in a single frame.</summary>
        public double LongestUploadMilliseconds { get; private set; }

        /// <summary>Seconds from the first fragment handed over until the last one was planted; 0 until then.</summary>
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
            system._settings = SettingsOverride ?? VegetationSettings.Default;
            system._ivyRange = materials.IvyMaterial.GetFloat(s_fadeEndId);
            system._grassRange = materials.GrassMaterial.GetFloat(s_fadeEndId);
            system._fernRange = materials.FernMaterial.GetFloat(s_fadeEndId);
            system._focus = world.transform.position;

            if (world.GetComponent<WorldWindDriver>() == null)
            {
                world.AddComponent<WorldWindDriver>();
            }

            Instance = system;
            return system;
        }

        /// <summary>Queues a fragment for planting. Main thread only.</summary>
        internal void Enqueue(RegionData region, Vector2Int coordinates, Transform root)
        {
            var job = new Job
            {
                Region = region,
                Coordinates = coordinates,
                Root = root,
                Origin = region.GetFragmentOrigin(coordinates.x, coordinates.y),
                Centre = root.position + new Vector3(MazeMetrics.FragmentSize * 0.5f, 0f, MazeMetrics.FragmentSize * 0.5f),
            };

            if (_enqueued == 0)
            {
                _startTime = Time.realtimeSinceStartupAsDouble;

                // Until a camera exists the player's spawn point is what matters.
                Vector3 spawn = transform.TransformPoint(region.GetNodeCenter(region.StartNode));
                lock (_gate)
                {
                    _focus = spawn;
                }
            }

            _enqueued++;
            SecondsToComplete = 0d;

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

        // Worker thread: plans and fills vertex arrays; never touches a Unity object.
        private void Work()
        {
            VegetationPlanner planner = null;
            VegetationMeshBuilder builder = null;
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
                }

                var watch = Stopwatch.StartNew();
                try
                {
                    if (planner == null || !ReferenceEquals(planner.Field.Region, job.Region))
                    {
                        planner = new VegetationPlanner(job.Region, _settings);
                        builder = new VegetationMeshBuilder(_settings);
                    }

                    planner.Plan(job.Coordinates.x, job.Coordinates.y, plan);
                    builder.Build(plan, job.Origin, job.Ivy, job.Grass, job.Ferns);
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
            return _pool.Count > 0 ? _pool.Pop() : new FoliageMeshData();
        }

        private void Update()
        {
            Camera viewer = Camera.main;
            Vector3 focus = viewer != null ? viewer.transform.position : _focus;

            var watch = Stopwatch.StartNew();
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
                if (watch.Elapsed.TotalMilliseconds >= UploadBudgetMilliseconds)
                {
                    break;
                }
            }

            if (uploaded)
            {
                double spent = watch.Elapsed.TotalMilliseconds;
                UploadMilliseconds += spent;
                LongestUploadMilliseconds = Math.Max(LongestUploadMilliseconds, spent);

                if (IsComplete)
                {
                    SecondsToComplete = Time.realtimeSinceStartupAsDouble - _startTime;
                    Debug.Log(string.Format(
                        CultureInfo.InvariantCulture,
                        "[Vegetation] {0} fragments planted {1:F2} s after the first was queued: {2} triangles ({3} ivy, {4} grass, {5} fern), {6} vertices; worker thread {7:F0} ms, main thread {8:F0} ms in all, at most {9:F1} ms in one frame.",
                        _done, SecondsToComplete, TriangleCount, IvyTriangles, GrassTriangles, FernTriangles, VertexCount,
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
            _done++;
            WorkerMilliseconds += job.Milliseconds;

            try
            {
                if (job.Error != null)
                {
                    Debug.LogException(job.Error);
                }
                else if (job.Root != null && !(job.Ivy.IsEmpty && job.Grass.IsEmpty && job.Ferns.IsEmpty))
                {
                    var part = new GameObject(PartObjectName);
                    part.transform.SetParent(job.Root, false);
                    var vegetation = part.AddComponent<FragmentVegetation>();
                    vegetation.Initialize(job.Coordinates, job.Ivy, job.Grass, job.Ferns, _materials, IvyCastsShadows);

                    _built.Add(vegetation);
                    IvyTriangles += vegetation.IvyTriangles;
                    GrassTriangles += vegetation.GrassTriangles;
                    FernTriangles += vegetation.FernTriangles;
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
                _pool.Push(job.Ivy);
                _pool.Push(job.Grass);
                _pool.Push(job.Ferns);
            }
        }

        // Beyond the distance at which the shader has dissolved every card of a kind, the
        // renderer of that kind is switched off, so it costs neither culling nor vertices.
        private void CullByDistance(Vector3 viewer)
        {
            for (int i = _built.Count - 1; i >= 0; i--)
            {
                FragmentVegetation vegetation = _built[i];
                if (vegetation == null)
                {
                    _built.RemoveAt(i);
                    continue;
                }

                float distance = Mathf.Sqrt(vegetation.WorldBounds.SqrDistance(viewer));
                SetVisible(vegetation.IvyRenderer, distance < _ivyRange);
                SetVisible(vegetation.GrassRenderer, distance < _grassRange);
                SetVisible(vegetation.FernRenderer, distance < _fernRange);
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
