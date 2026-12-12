using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Landmarks
{
    /// <summary>
    /// The boundary walls of the regions, seen from afar. They are the tallest walls of the
    /// labyrinth and would otherwise appear out of nowhere when their fragments load. So
    /// every known region shows a plain stand-in for each stretch of its south and west
    /// wall whose fragment is not loaded: a box of the wall's size, drawn with the wall
    /// stone of the region's land, ten triangles, no collider. When the fragment arrives the stand-in is
    /// hidden and the real wall, with its gateway and buttresses, is there instead.
    /// Two meshes serve every stretch of the world; the objects are pooled.
    /// </summary>
    public sealed class FarWallSystem : IDisposable
    {
        private sealed class RegionEntry
        {
            public Transform Root;
            public GameObject[] South;
            public GameObject[] West;
        }

        private readonly Transform _root;
        private readonly Transform _poolRoot;
        private readonly Func<LandKind, Material> _wallMaterial;
        private readonly Dictionary<Vector2Int, RegionEntry> _regions = new Dictionary<Vector2Int, RegionEntry>();
        private readonly Stack<GameObject> _southPool = new Stack<GameObject>();
        private readonly Stack<GameObject> _westPool = new Stack<GameObject>();
        private readonly Stack<Transform> _rootPool = new Stack<Transform>();
        private Mesh _southMesh;
        private Mesh _westMesh;

        /// <param name="wallMaterial">The wall material of a land; null draws nothing useful (tests).</param>
        public FarWallSystem(Transform parent, Func<LandKind, Material> wallMaterial)
        {
            _root = new GameObject("Far Walls").transform;
            _root.SetParent(parent, false);
            var pool = new GameObject("Far Wall Pool");
            pool.SetActive(false);
            _poolRoot = pool.transform;
            _poolRoot.SetParent(_root, false);
            _wallMaterial = wallMaterial;
        }

        public int RegionCount => _regions.Count;

        /// <summary>Stand-ins shown right now.</summary>
        public int VisibleCount { get; private set; }

        public int PooledCount => _southPool.Count + _westPool.Count;

        /// <summary>Stand-in objects ever made; stays flat once the pools are warm.</summary>
        public int CreatedCount { get; private set; }

        /// <summary>A region has become known; none of its fragments is loaded yet.</summary>
        public void Add(RegionData region, Vector3 regionPosition)
        {
            if (_regions.ContainsKey(region.Coordinates))
            {
                return;
            }

            if (_southMesh == null)
            {
                float height = region.GetWallHeight(1, 0);
                float thickness = MazeMetrics.TileSize(0);
                _southMesh = BuildMesh("Far Wall South", new Vector3(MazeMetrics.FragmentSize, height, thickness), true);
                _westMesh = BuildMesh("Far Wall West", new Vector3(thickness, height, MazeMetrics.FragmentSize), false);
            }

            Transform root = _rootPool.Count > 0 ? _rootPool.Pop() : new GameObject().transform;
            root.name = $"Far Walls {region.Coordinates.x},{region.Coordinates.y}";
            root.SetParent(_root, false);
            root.localPosition = regionPosition;

            var entry = new RegionEntry { Root = root, South = new GameObject[region.FragmentsX], West = new GameObject[region.FragmentsY] };
            Material material = _wallMaterial != null ? _wallMaterial(region.Land) : null;
            for (int i = 0; i < entry.South.Length; i++)
            {
                entry.South[i] = Acquire(true, root, new Vector3(i * MazeMetrics.FragmentSize, 0f, 0f), material);
            }

            for (int i = 0; i < entry.West.Length; i++)
            {
                entry.West[i] = Acquire(false, root, new Vector3(0f, 0f, i * MazeMetrics.FragmentSize), material);
            }

            _regions.Add(region.Coordinates, entry);
        }

        /// <summary>A region has been forgotten: its stand-ins go back to the pools.</summary>
        public void Remove(Vector2Int coordinates)
        {
            if (!_regions.TryGetValue(coordinates, out RegionEntry entry))
            {
                return;
            }

            _regions.Remove(coordinates);
            Release(entry.South, _southPool);
            Release(entry.West, _westPool);
            entry.Root.SetParent(_poolRoot, false);
            _rootPool.Push(entry.Root);
        }

        /// <summary>A fragment has been loaded or is being unloaded: the real wall replaces the stand-in or the other way round.</summary>
        public void SetLoaded(Vector2Int region, Vector2Int fragment, bool loaded)
        {
            if (!_regions.TryGetValue(region, out RegionEntry entry))
            {
                return;
            }

            if (fragment.y == 0 && fragment.x >= 0 && fragment.x < entry.South.Length)
            {
                Show(entry.South[fragment.x], !loaded);
            }

            if (fragment.x == 0 && fragment.y >= 0 && fragment.y < entry.West.Length)
            {
                Show(entry.West[fragment.y], !loaded);
            }
        }

        /// <summary>True when the stand-in for a stretch of a region's south (or west) wall is shown.</summary>
        public bool IsShown(Vector2Int region, bool south, int index)
        {
            return _regions.TryGetValue(region, out RegionEntry entry) && (south ? entry.South : entry.West)[index].activeSelf;
        }

        /// <summary>The world has re-centred itself: the stand-ins move with it.</summary>
        public void Shift(Vector3 offset)
        {
            foreach (RegionEntry entry in _regions.Values)
            {
                entry.Root.localPosition += offset;
            }
        }

        public void Dispose()
        {
            _regions.Clear();
            _southPool.Clear();
            _westPool.Clear();
            _rootPool.Clear();
            VisibleCount = 0;
            Destroy(_southMesh);
            Destroy(_westMesh);
            if (_root != null)
            {
                Destroy(_root.gameObject);
            }
        }

        private GameObject Acquire(bool south, Transform root, Vector3 position, Material material)
        {
            Stack<GameObject> pool = south ? _southPool : _westPool;
            GameObject go;
            MeshRenderer renderer;
            if (pool.Count > 0)
            {
                go = pool.Pop();
                renderer = go.GetComponent<MeshRenderer>();
            }
            else
            {
                go = new GameObject(south ? "Far Wall South" : "Far Wall West");
                go.AddComponent<MeshFilter>().sharedMesh = south ? _southMesh : _westMesh;
                renderer = go.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                CreatedCount++;
            }

            // A pooled stand-in may come from a region of another land.
            if (renderer.sharedMaterial != material)
            {
                renderer.sharedMaterial = material;
            }

            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            if (!go.activeSelf)
            {
                go.SetActive(true);
            }

            VisibleCount++;
            return go;
        }

        private void Release(GameObject[] stretches, Stack<GameObject> pool)
        {
            foreach (GameObject go in stretches)
            {
                Show(go, false);
                go.transform.SetParent(_poolRoot, false);
                pool.Push(go);
            }
        }

        private void Show(GameObject go, bool show)
        {
            if (go.activeSelf != show)
            {
                go.SetActive(show);
                VisibleCount += show ? 1 : -1;
            }
        }

        // Both long faces and the top of a wall; vertex colours as on the real walls.
        private static Mesh BuildMesh(string name, Vector3 size, bool alongX)
        {
            var buffer = new MeshBuffer();
            float top = size.y;
            float knee = Mathf.Max(0.5f, top - FragmentMeshBuilder.TopDepthRange);
            if (alongX)
            {
                AddFace(buffer, new Vector3(size.x, 0f, size.z), Vector3.left, size.x, Vector3.forward, top, knee);
                AddFace(buffer, Vector3.zero, Vector3.right, size.x, Vector3.back, top, knee);
            }
            else
            {
                AddFace(buffer, new Vector3(size.x, 0f, 0f), Vector3.forward, size.z, Vector3.right, top, knee);
                AddFace(buffer, new Vector3(0f, 0f, size.z), Vector3.back, size.z, Vector3.left, top, knee);
            }

            int first = buffer.VertexCount;
            var open = new Color32(255, 128, 128, 0);
            var tangent = new Vector4(1f, 0f, 0f, -1f);
            buffer.AddVertex(new Vector3(0f, top, 0f), Vector3.up, tangent, Vector2.zero, open);
            buffer.AddVertex(new Vector3(size.x, top, 0f), Vector3.up, tangent, new Vector2(size.x, 0f), open);
            buffer.AddVertex(new Vector3(0f, top, size.z), Vector3.up, tangent, new Vector2(0f, size.z), open);
            buffer.AddVertex(new Vector3(size.x, top, size.z), Vector3.up, tangent, new Vector2(size.x, size.z), open);
            buffer.AddGridQuads(first, 1, 1);
            return buffer.ToMesh(name);
        }

        // Three rows of vertices: the ground, the height below which the depth under the top
        // no longer grows, and the top.
        private static void AddFace(MeshBuffer buffer, Vector3 corner, Vector3 right, float width, Vector3 normal, float top, float knee)
        {
            var tangent = new Vector4(right.x, right.y, right.z, -1f);
            int first = buffer.VertexCount;
            for (int row = 0; row < 3; row++)
            {
                float y = row == 0 ? 0f : row == 1 ? knee : top;
                for (int column = 0; column <= 1; column++)
                {
                    Vector3 position = corner + right * (column * width) + Vector3.up * y;
                    float openness = Mathf.Lerp(0.45f, 1f, y / top);
                    float depth = Mathf.Clamp01((top - y) / FragmentMeshBuilder.TopDepthRange);
                    var color = new Color32((byte)Mathf.RoundToInt(openness * 255f), 128, 128, (byte)Mathf.RoundToInt(depth * 255f));
                    buffer.AddVertex(position, normal, tangent, new Vector2(Vector3.Dot(position, right), y), color);
                }
            }

            buffer.AddGridQuads(first, 1, 2);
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
