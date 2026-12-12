using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Generation;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The generated world of stage 1: one region. Generates the data, builds the fragments
    /// over several frames, lets the decorators dress them, builds the NavMesh and only then
    /// announces itself through <see cref="WorldEvents"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MazeWorld : MonoBehaviour, IWorld
    {
        /// <summary>Seed used when nothing overrides it.</summary>
        public const int DefaultSeed = 1977;

        private const double FrameBudgetMilliseconds = 8d;
        private const float SpawnSampleRadius = 2f;

        private readonly List<MazeFragment> _fragments = new List<MazeFragment>(64);
        private readonly List<Vector3> _enemySpawnPoints = new List<Vector3>(16);
        private MazeFragment[] _fragmentGrid;
        private MazeMaterialSet _materials;
        private NavMeshData _navMeshData;

        /// <summary>
        /// Set before the world starts to generate a particular seed, for tests and tools.
        /// Null means <see cref="DefaultSeed"/>. It is not cleared automatically.
        /// </summary>
        public static int? SeedOverride { get; set; }

        /// <summary>Set before the world starts to generate with other settings. Null means the defaults.</summary>
        public static RegionSettings SettingsOverride { get; set; }

        /// <summary>The world that exists right now (ready or still building), or null.</summary>
        public static MazeWorld Instance { get; private set; }

        public int Seed { get; private set; }

        /// <summary>The generated data. Available from the first frame, before the world is ready.</summary>
        public RegionData Region { get; private set; }

        /// <summary>The fragments built so far; each sits on its fragment root object.</summary>
        public IReadOnlyList<MazeFragment> Fragments => _fragments;

        /// <summary>True once geometry and NavMesh exist and <see cref="WorldEvents"/> has announced the world.</summary>
        public bool IsReady { get; private set; }

        public Vector3 PlayerSpawnPosition { get; private set; }

        public Quaternion PlayerSpawnRotation { get; private set; } = Quaternion.identity;

        /// <summary>The Beacon lies to the north: +Z.</summary>
        public Vector3 BeaconDirection => Vector3.forward;

        /// <summary>
        /// Points on the NavMesh where enemies may be placed, ordered by walking distance from
        /// the player spawn, nearest first. Empty until the world is ready.
        /// </summary>
        public IReadOnlyList<Vector3> EnemySpawnPoints => _enemySpawnPoints;

        /// <summary>The surface that owns the runtime NavMesh. Null until the NavMesh build starts.</summary>
        public NavMeshSurface NavMeshSurface { get; private set; }

        /// <summary>Time spent generating the region data.</summary>
        public double GenerationMilliseconds { get; private set; }

        /// <summary>Time spent building meshes, colliders and fragment objects, without the waits between frames.</summary>
        public double MeshBuildMilliseconds { get; private set; }

        /// <summary>Time spent inside fragment decorators.</summary>
        public double DecorationMilliseconds { get; private set; }

        /// <summary>Wall-clock time of the asynchronous NavMesh build.</summary>
        public double NavMeshBuildMilliseconds { get; private set; }

        public int TriangleCount { get; private set; }

        public int VertexCount { get; private set; }

        /// <summary>The fragment at the given fragment coordinates, or null if it is not built or out of range.</summary>
        public MazeFragment GetFragment(int fragmentX, int fragmentY)
        {
            if (Region == null || _fragmentGrid == null || fragmentX < 0 || fragmentY < 0 || fragmentX >= Region.FragmentsX || fragmentY >= Region.FragmentsY)
            {
                return null;
            }

            return _fragmentGrid[fragmentY * Region.FragmentsX + fragmentX];
        }

        public float GetDepth(Vector3 worldPosition)
        {
            return Vector3.Dot(worldPosition - PlayerSpawnPosition, BeaconDirection);
        }

        private void Awake()
        {
            Instance = this;
        }

        private IEnumerator Start()
        {
            var total = Stopwatch.StartNew();

            // The stone and ground shaders read this global; the weather takes it over later.
            WorldWetness.ResetToDefault();

            Seed = SeedOverride ?? DefaultSeed;
            var watch = Stopwatch.StartNew();
            Region = RegionGenerator.Generate(Seed, SettingsOverride);
            GenerationMilliseconds = watch.Elapsed.TotalMilliseconds;

            PlayerSpawnPosition = transform.TransformPoint(Region.GetNodeCenter(Region.StartNode));
            PlayerSpawnRotation = Quaternion.LookRotation(transform.TransformDirection(MazeDirections.ToVector3(Region.StartFacing)), Vector3.up);

            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[MazeWorld] Seed {0}: generated {1} x {2} nodes in {3:F1} ms ({4} chambers, {5} dead ends, main route {6} m).",
                Seed, Region.NodesX, Region.NodesY, GenerationMilliseconds, Region.Chambers.Count, Region.DeadEnds.Count,
                (Region.MainRoute.Count - 1) * MazeMetrics.NodePitch));

            yield return BuildFragments();
            yield return BuildNavMesh();
            CollectEnemySpawnPoints();

            IsReady = true;
            Debug.Log(string.Format(
                CultureInfo.InvariantCulture,
                "[MazeWorld] Ready in {0:F0} ms. Seed {1}: generation {2:F1} ms, meshes {3:F0} ms ({4} fragments, {5} triangles, {6} vertices), decoration {7:F0} ms, NavMesh {8:F0} ms, enemy spawn points {9}/{10}.",
                total.Elapsed.TotalMilliseconds, Seed, GenerationMilliseconds, MeshBuildMilliseconds, _fragments.Count, TriangleCount, VertexCount,
                DecorationMilliseconds, NavMeshBuildMilliseconds, _enemySpawnPoints.Count, Region.EnemySpawnNodes.Count));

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

        // Fragments are built nearest to the spawn first, a few per frame.
        private IEnumerator BuildFragments()
        {
            _materials = MazeMaterialSet.Resolve();
            if (_materials.UsesFallback)
            {
                Debug.Log($"[MazeWorld] No complete '{MazeVisualSettings.ResourcePath}' asset in Resources: using plain grey materials. Run Tools/Labyrinth/Build World Materials.");
            }

            int fragmentsX = Region.FragmentsX;
            int fragmentsY = Region.FragmentsY;
            _fragmentGrid = new MazeFragment[fragmentsX * fragmentsY];

            var order = new List<Vector2Int>(fragmentsX * fragmentsY);
            for (int fy = 0; fy < fragmentsY; fy++)
            {
                for (int fx = 0; fx < fragmentsX; fx++)
                {
                    order.Add(new Vector2Int(fx, fy));
                }
            }

            var spawnFragment = new Vector2Int(Region.StartNode.x / MazeMetrics.FragmentNodes, Region.StartNode.y / MazeMetrics.FragmentNodes);
            order.Sort((a, b) =>
            {
                int byDistance = (a - spawnFragment).sqrMagnitude.CompareTo((b - spawnFragment).sqrMagnitude);
                if (byDistance != 0)
                {
                    return byDistance;
                }

                return a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);
            });

            var builder = new FragmentMeshBuilder(Region);
            var frame = Stopwatch.StartNew();
            var step = new Stopwatch();

            for (int i = 0; i < order.Count; i++)
            {
                Vector2Int coordinates = order[i];

                step.Restart();
                MazeFragment fragment = BuildFragment(builder, coordinates);
                MeshBuildMilliseconds += step.Elapsed.TotalMilliseconds;

                if (FragmentDecorators.Count > 0)
                {
                    step.Restart();
                    FragmentDecorators.Decorate(new FragmentContext(Region, coordinates, fragment.transform));
                    DecorationMilliseconds += step.Elapsed.TotalMilliseconds;
                }

                if (frame.Elapsed.TotalMilliseconds >= FrameBudgetMilliseconds)
                {
                    yield return null;
                    frame.Restart();
                }
            }
        }

        private MazeFragment BuildFragment(FragmentMeshBuilder builder, Vector2Int coordinates)
        {
            var root = new GameObject($"Fragment {coordinates.x},{coordinates.y}");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = Region.GetFragmentOrigin(coordinates.x, coordinates.y);

            Mesh walls = builder.BuildWalls(coordinates.x, coordinates.y);
            Mesh ground = builder.BuildGround(coordinates.x, coordinates.y);

            var fragment = root.AddComponent<MazeFragment>();
            fragment.Initialize(Region, coordinates, walls, ground, _materials.Wall, _materials.Ground);

            _fragments.Add(fragment);
            _fragmentGrid[coordinates.y * Region.FragmentsX + coordinates.x] = fragment;
            TriangleCount += fragment.TriangleCount;
            VertexCount += fragment.VertexCount;
            return fragment;
        }

        // The NavMesh is built in the background from the colliders of everything under the world.
        private IEnumerator BuildNavMesh()
        {
            var watch = Stopwatch.StartNew();

            NavMeshSurface = gameObject.AddComponent<NavMeshSurface>();
            NavMeshSurface.collectObjects = CollectObjects.Children;
            NavMeshSurface.layerMask = GameLayers.GroundMask | GameLayers.WallMask | GameLayers.PropMask;
            NavMeshSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;

            _navMeshData = new NavMeshData(NavMeshSurface.agentTypeID) { name = "MazeWorld NavMesh" };
            NavMeshSurface.navMeshData = _navMeshData;
            NavMeshSurface.AddData();

            AsyncOperation build = NavMeshSurface.UpdateNavMesh(_navMeshData);
            while (!build.isDone)
            {
                yield return null;
            }

            NavMeshBuildMilliseconds = watch.Elapsed.TotalMilliseconds;
        }

        private void CollectEnemySpawnPoints()
        {
            _enemySpawnPoints.Clear();
            int rejected = 0;

            // The region lists its spawn nodes by walking distance from the start already.
            for (int i = 0; i < Region.EnemySpawnNodes.Count; i++)
            {
                Vector3 position = transform.TransformPoint(Region.GetNodeCenter(Region.EnemySpawnNodes[i]));
                if (NavMesh.SamplePosition(position, out NavMeshHit hit, SpawnSampleRadius, NavMesh.AllAreas))
                {
                    _enemySpawnPoints.Add(hit.position);
                }
                else
                {
                    rejected++;
                }
            }

            if (rejected > 0)
            {
                Debug.LogWarning($"[MazeWorld] {rejected} enemy spawn nodes are not on the NavMesh and were dropped.");
            }

            if (!NavMesh.SamplePosition(PlayerSpawnPosition, out NavMeshHit _, SpawnSampleRadius, NavMesh.AllAreas))
            {
                Debug.LogWarning("[MazeWorld] The player spawn position is not on the NavMesh.");
            }
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(WorldEvents.Current, this))
            {
                WorldEvents.RaiseUnloaded();
            }

            if (Instance == this)
            {
                Instance = null;
            }

            IsReady = false;

            if (NavMeshSurface != null)
            {
                NavMeshSurface.RemoveData();
            }

            if (_navMeshData != null)
            {
                Destroy(_navMeshData);
                _navMeshData = null;
            }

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
