using System;
using System.Collections.Generic;
using System.Diagnostics;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Landmarks
{
    /// <summary>
    /// Puts the landmarks of every region the world knows into the scene. A region is known
    /// long before any of its fragments is loaded, so its towers and great trees stand on the
    /// horizon, fading into the fog like everything else, while the labyrinth under them is
    /// not there yet. One landmark is one small mesh and one draw; it is solid from the start,
    /// so nothing has to change when the player comes near. Objects and meshes are pooled.
    /// At most one landmark is built per frame.
    /// </summary>
    public sealed class LandmarkSystem : IDisposable
    {
        private sealed class RegionEntry
        {
            public Transform Root;
            public RegionData Region;
            public IReadOnlyList<Landmark> Landmarks;
            public readonly List<LandmarkObject> Objects = new List<LandmarkObject>();
            public int Built;
        }

        private readonly Transform _root;
        private readonly Transform _poolRoot;
        private readonly Func<LandKind, Material> _wallMaterial;
        private readonly Func<Material> _barkMaterial;
        private Material _bark;
        private readonly Dictionary<Vector2Int, RegionEntry> _regions = new Dictionary<Vector2Int, RegionEntry>();
        private readonly List<RegionEntry> _pending = new List<RegionEntry>();
        private readonly Stack<LandmarkObject> _towerPool = new Stack<LandmarkObject>();
        private readonly Stack<LandmarkObject> _treePool = new Stack<LandmarkObject>();
        private readonly Stack<Transform> _rootPool = new Stack<Transform>();
        private readonly List<LandmarkObject> _all = new List<LandmarkObject>();
        private readonly TowerMeshBuilder _towers = new TowerMeshBuilder();
        private readonly DeadTreeMeshBuilder _trees = new DeadTreeMeshBuilder();

        /// <param name="wallMaterial">The wall material of a land, for the towers; may be null (tests).</param>
        /// <param name="barkMaterial">Asked for the bark of the great trees when the first one is built.</param>
        public LandmarkSystem(Transform parent, Func<LandKind, Material> wallMaterial, Func<Material> barkMaterial)
        {
            _root = new GameObject("Landmarks").transform;
            _root.SetParent(parent, false);
            var pool = new GameObject("Landmark Pool");
            pool.SetActive(false);
            _poolRoot = pool.transform;
            _poolRoot.SetParent(_root, false);
            _wallMaterial = wallMaterial;
            _barkMaterial = barkMaterial;
        }

        /// <summary>Regions whose landmarks are in the scene or waiting to be built.</summary>
        public int RegionCount => _regions.Count;

        /// <summary>Landmarks standing in the scene.</summary>
        public int ActiveCount { get; private set; }

        /// <summary>Landmarks not built yet.</summary>
        public int PendingCount { get; private set; }

        public int PooledCount => _towerPool.Count + _treePool.Count;

        /// <summary>Landmark objects ever made; stays flat once the pools are warm.</summary>
        public int CreatedCount => _all.Count;

        /// <summary>Triangles of the landmarks standing in the scene.</summary>
        public int Triangles { get; private set; }

        public double LongestBuildMilliseconds { get; private set; }

        public double TotalBuildMilliseconds { get; private set; }

        /// <summary>A region has become known: its landmarks are queued.</summary>
        public void Add(RegionData region, IReadOnlyList<Landmark> landmarks, Vector3 regionPosition)
        {
            if (landmarks == null || _regions.ContainsKey(region.Coordinates))
            {
                return;
            }

            Transform root = _rootPool.Count > 0 ? _rootPool.Pop() : new GameObject().transform;
            root.name = $"Landmarks {region.Coordinates.x},{region.Coordinates.y}";
            root.SetParent(_root, false);
            root.localPosition = regionPosition;
            var entry = new RegionEntry { Root = root, Region = region, Landmarks = landmarks };
            _regions.Add(region.Coordinates, entry);
            if (landmarks.Count > 0)
            {
                _pending.Add(entry);
                PendingCount += landmarks.Count;
            }
        }

        /// <summary>A region has been forgotten: its landmarks go back to the pools.</summary>
        public void Remove(Vector2Int coordinates)
        {
            if (!_regions.TryGetValue(coordinates, out RegionEntry entry))
            {
                return;
            }

            _regions.Remove(coordinates);
            if (_pending.Remove(entry))
            {
                PendingCount -= entry.Landmarks.Count - entry.Built;
            }

            foreach (LandmarkObject landmark in entry.Objects)
            {
                ActiveCount--;
                Triangles -= landmark.Triangles;
                landmark.Transform.SetParent(_poolRoot, false);
                (landmark.IsTower ? _towerPool : _treePool).Push(landmark);
            }

            entry.Objects.Clear();
            entry.Root.SetParent(_poolRoot, false);
            _rootPool.Push(entry.Root);
        }

        /// <summary>
        /// Builds the next waiting landmark, if any. Call once per frame. Trees wait until
        /// their bark has been loaded; towers are built meanwhile.
        /// </summary>
        public void Update()
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                RegionEntry entry = _pending[i];
                if (entry.Landmarks[entry.Built].IsTower || HasBark())
                {
                    BuildNext(i);
                    return;
                }
            }
        }

        /// <summary>Builds everything that waits; for tools and tests.</summary>
        public void BuildNow()
        {
            while (_pending.Count > 0)
            {
                BuildNext(0);
            }
        }

        private bool HasBark()
        {
            if (_bark == null && _barkMaterial != null)
            {
                _bark = _barkMaterial();
            }

            return _bark != null || _barkMaterial == null;
        }

        /// <summary>The world has re-centred itself: the landmarks move with it.</summary>
        public void Shift(Vector3 offset)
        {
            foreach (RegionEntry entry in _regions.Values)
            {
                entry.Root.localPosition += offset;
            }
        }

        /// <summary>Scene positions of the landmarks of a known region that are built; for tools and tests.</summary>
        public void GetPositions(Vector2Int coordinates, List<Vector3> results)
        {
            results.Clear();
            if (_regions.TryGetValue(coordinates, out RegionEntry entry))
            {
                foreach (LandmarkObject landmark in entry.Objects)
                {
                    results.Add(landmark.Transform.position);
                }
            }
        }

        public void Dispose()
        {
            foreach (LandmarkObject landmark in _all)
            {
                Destroy(landmark.Mesh);
            }

            _all.Clear();
            _regions.Clear();
            _pending.Clear();
            _towerPool.Clear();
            _treePool.Clear();
            _rootPool.Clear();
            ActiveCount = 0;
            PendingCount = 0;
            Triangles = 0;
            if (_root != null)
            {
                Destroy(_root.gameObject);
            }
        }

        private void BuildNext(int pendingIndex)
        {
            long started = Stopwatch.GetTimestamp();
            RegionEntry entry = _pending[pendingIndex];
            Landmark landmark = entry.Landmarks[entry.Built++];
            PendingCount--;
            if (entry.Built >= entry.Landmarks.Count)
            {
                _pending.RemoveAt(pendingIndex);
            }

            LandmarkObject made = Acquire(landmark.IsTower);
            made.Transform.SetParent(entry.Root, false);
            made.Transform.localPosition = landmark.Position;
            if (landmark.IsTower)
            {
                Vector2 absolute = entry.Region.AbsoluteOrigin;
                _towers.BuildInto(made.Mesh, landmark, entry.Region.WorldSeed, landmark.Position + new Vector3(absolute.x, 0f, absolute.y));
                // A pooled tower may come from a region of another land: it wears this one's stone.
                Material stone = _wallMaterial != null ? _wallMaterial(entry.Region.Land) : null;
                if (made.Renderer.sharedMaterial != stone)
                {
                    made.Renderer.sharedMaterial = stone;
                }

                made.Triangles = _towers.TriangleCount;
                var size = new Vector3(landmark.Width, landmark.Height, landmark.Width);
                var centre = new Vector3(0f, landmark.Height * 0.5f, 0f);
                made.Box.center = centre;
                made.Box.size = size;
                made.Obstacle.center = centre;
                made.Obstacle.size = size;
            }
            else
            {
                _trees.BuildInto(made.Mesh, landmark.Seed, landmark.Height);
                made.Mesh.RecalculateBounds();
                made.Triangles = _trees.TriangleCount;
                if (made.Renderer.sharedMaterial == null)
                {
                    HasBark();
                    made.Renderer.sharedMaterial = _bark;
                }

                made.Renderer.SetShaderUserValue(PropShading.Pack(0.85f, landmark.Seed));
                float radius = landmark.Width * 0.6f;
                float height = landmark.Height * 0.5f;
                var centre = new Vector3(0f, height * 0.5f, 0f);
                made.Capsule.center = centre;
                made.Capsule.radius = radius;
                made.Capsule.height = height;
                made.Obstacle.center = centre;
                made.Obstacle.radius = radius;
                made.Obstacle.height = height;
            }

            entry.Objects.Add(made);
            ActiveCount++;
            Triangles += made.Triangles;

            double elapsed = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            TotalBuildMilliseconds += elapsed;
            LongestBuildMilliseconds = Math.Max(LongestBuildMilliseconds, elapsed);
        }

        private LandmarkObject Acquire(bool tower)
        {
            Stack<LandmarkObject> pool = tower ? _towerPool : _treePool;
            if (pool.Count > 0)
            {
                return pool.Pop();
            }

            var go = new GameObject(tower ? "Tower" : "Great Tree") { layer = tower ? GameLayers.Wall : GameLayers.Prop };
            var mesh = new Mesh { name = go.name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            var made = new LandmarkObject { GameObject = go, Transform = go.transform, Mesh = mesh, Renderer = renderer, IsTower = tower };
            NavMeshObstacle obstacle = go.AddComponent<NavMeshObstacle>();
            if (tower)
            {
                made.Box = go.AddComponent<BoxCollider>();
                obstacle.shape = NavMeshObstacleShape.Box;
            }
            else
            {
                made.Capsule = go.AddComponent<CapsuleCollider>();
                made.Capsule.direction = 1;
                obstacle.shape = NavMeshObstacleShape.Capsule;
            }

            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            made.Obstacle = obstacle;
            _all.Add(made);
            return made;
        }

        private static void Destroy(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(target);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
