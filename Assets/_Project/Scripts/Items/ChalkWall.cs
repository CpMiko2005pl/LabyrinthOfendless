using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Items
{
    /// <summary>
    /// Draws chalk marks on the wall the player looks at and shows the marks of
    /// <see cref="ChalkMarks.World"/>: one mesh per region, for the player's region and its
    /// neighbours. A mark is a quad of the atlas T_ChalkMarks a few millimetres off the wall,
    /// drawn by Labyrinth/Chalk. Pressing again on a mark turns it into the next shape, for free.
    /// </summary>
    public sealed class ChalkWall : MonoBehaviour
    {
        /// <summary>How far the hand reaches to a wall, metres from the eye.</summary>
        public const float Reach = 2.2f;

        /// <summary>Width of a fresh mark, metres.</summary>
        public const float MarkSize = 0.44f;

        // A wall is a surface no further than this from vertical.
        private const float MaxWallTilt = 0.35f;

        private sealed class RegionMesh
        {
            public GameObject Host;
            public Mesh Mesh;
        }

        private readonly Dictionary<Vector2Int, RegionMesh> _meshes = new Dictionary<Vector2Int, RegionMesh>();
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();
        private ItemResources _resources;
        private AudioSource _voice;
        private bool _warned;

        public static ChalkWall Create()
        {
            var host = new GameObject("Chalk");
            var wall = host.AddComponent<ChalkWall>();
            wall._resources = ItemResources.Load();
            wall._voice = host.AddComponent<AudioSource>();
            wall._voice.playOnAwake = false;
            wall._voice.spatialBlend = 1f;
            wall._voice.minDistance = 1f;
            wall._voice.maxDistance = 12f;
            wall._voice.rolloffMode = AudioRolloffMode.Linear;
            return wall;
        }

        private void OnEnable()
        {
            ChalkMarks.World.Changed += Rebuild;
            WorldEvents.OriginShifted += Shift;
            WorldEvents.RegionChanged += OnRegionChanged;
            WorldEvents.AreaChanged += ShowNearby;
        }

        private void OnDisable()
        {
            ChalkMarks.World.Changed -= Rebuild;
            WorldEvents.OriginShifted -= Shift;
            WorldEvents.RegionChanged -= OnRegionChanged;
            WorldEvents.AreaChanged -= ShowNearby;
        }

        private void Start()
        {
            UseCurrentWorld();
            foreach (Vector2Int region in new List<Vector2Int>(ChalkMarks.World.Regions))
            {
                Rebuild(region);
            }
        }

        private void OnDestroy()
        {
            foreach (RegionMesh entry in _meshes.Values)
            {
                if (entry.Mesh != null) Destroy(entry.Mesh);
            }
        }

        /// <summary>
        /// Draws on the wall in front of <paramref name="eye"/>, or turns the mark already there
        /// into the next shape. Returns what to tell the player; <paramref name="used"/> is true
        /// when a stroke of chalk went on it.
        /// </summary>
        public string Draw(Transform eye, Supplies bag, out bool used)
        {
            used = false;
            UseCurrentWorld();
            if (!Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, Reach, GameLayers.WallMask, QueryTriggerInteraction.Ignore))
            {
                return "Podejdź do muru";
            }

            Vector3 normal = hit.normal;
            if (Mathf.Abs(normal.y) > MaxWallTilt)
            {
                return "Kredą tylko po murze";
            }

            normal = new Vector3(normal.x, 0f, normal.z).normalized;
            Vector2Int region = RegionAt(hit.point);
            Vector3 absolute = WorldOrigin.ToAbsolute(hit.point + normal * 0.004f);
            ChalkMarks marks = ChalkMarks.World;

            int near = marks.FindNear(region, absolute, normal, MarkSize * 0.45f);
            if (near >= 0)
            {
                int shape = marks.NextShape(region, near);
                Stroke(hit.point);
                return "Znak: " + ChalkMarks.NameOf(shape);
            }

            if (bag.Chalk <= 0)
            {
                return "Brak kredy";
            }

            float size = FitOnWall(hit.point, normal, ChalkMarks.PointingFor(eye.forward, normal));
            if (size <= 0f)
            {
                return "Za mało miejsca na murze";
            }

            bag.UseChalk();
            used = true;
            uint hash = Hash(absolute);
            Vector3 along = ChalkMarks.PointingFor(eye.forward, normal);
            // A hand does not draw true: a few degrees off, a little bigger or smaller.
            along = Quaternion.AngleAxis(((hash & 0xFF) / 255f - 0.5f) * 10f, normal) * along;
            marks.Add(region, new ChalkMark
            {
                Position = absolute,
                Normal = normal,
                Along = along,
                Shape = 0,
                Size = size * Mathf.Lerp(0.92f, 1.06f, ((hash >> 8) & 0xFF) / 255f),
                Seed = ((hash >> 16) & 0xFF) / 255f,
            });
            Stroke(hit.point);
            return bag.Chalk > 0 ? $"Strzałka   •   [V] na niej zmienia znak   •   Kredy: {bag.Chalk}" : "Strzałka   •   Kreda się skończyła";
        }

        // The size a mark fits in without hanging over the edge of the wall: full, or smaller,
        // or 0 when even a small one would not fit.
        private static float FitOnWall(Vector3 point, Vector3 normal, Vector3 along)
        {
            Vector3 up = Vector3.Cross(along, normal);
            for (float size = MarkSize; size >= MarkSize * 0.55f; size *= 0.75f)
            {
                float half = size * 0.5f;
                bool fits = true;
                for (int corner = 0; corner < 4 && fits; corner++)
                {
                    Vector3 offset = along * (corner < 2 ? -half : half) + up * ((corner & 1) == 0 ? -half : half);
                    Vector3 from = point + offset + normal * 0.12f;
                    fits = Physics.Raycast(from, -normal, out RaycastHit hit, 0.24f, GameLayers.WallMask, QueryTriggerInteraction.Ignore)
                        && Vector3.Dot(hit.normal, normal) > 0.8f;
                }

                if (fits)
                {
                    return size;
                }
            }

            return 0f;
        }

        private void Stroke(Vector3 point)
        {
            AudioClip clip = _resources != null ? ItemResources.Pick(_resources.ChalkStrokes, Random.value) : null;
            if (clip == null)
            {
                return;
            }

            _voice.transform.position = point;
            _voice.pitch = Random.Range(0.92f, 1.08f);
            _voice.PlayOneShot(clip, 0.8f);
        }

        private static Vector2Int RegionAt(Vector3 scenePosition)
        {
            MazeWorld world = MazeWorld.Instance;
            return world != null && world.IsReady ? world.RegionAt(scenePosition) : Vector2Int.zero;
        }

        private static void UseCurrentWorld()
        {
            MazeWorld world = MazeWorld.Instance;
            if (world != null && world.IsReady)
            {
                ChalkMarks.World.UseWorld(world.Seed);
            }
        }

        private static uint Hash(Vector3 position)
        {
            unchecked
            {
                uint h = (uint)Mathf.RoundToInt(position.x * 100f) * 73856093u
                    ^ (uint)Mathf.RoundToInt(position.y * 100f) * 19349663u
                    ^ (uint)Mathf.RoundToInt(position.z * 100f) * 83492791u;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                return h;
            }
        }

        private void Rebuild(Vector2Int region)
        {
            IReadOnlyList<ChalkMark> marks = ChalkMarks.World.In(region);
            if (!_meshes.TryGetValue(region, out RegionMesh entry))
            {
                if (marks.Count == 0)
                {
                    return;
                }

                entry = NewRegionMesh(region);
                if (entry == null)
                {
                    return;
                }

                _meshes.Add(region, entry);
            }

            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _colors.Clear();
            _triangles.Clear();

            // Vertices are relative to the first mark, so they stay small however far the world goes.
            Vector3 anchor = marks.Count > 0 ? marks[0].Position : Vector3.zero;
            entry.Host.transform.SetPositionAndRotation(anchor - WorldOrigin.Offset, Quaternion.identity);
            for (int i = 0; i < marks.Count; i++)
            {
                AddQuad(marks[i], anchor);
            }

            entry.Mesh.Clear();
            entry.Mesh.SetVertices(_vertices);
            entry.Mesh.SetNormals(_normals);
            entry.Mesh.SetUVs(0, _uvs);
            entry.Mesh.SetColors(_colors);
            entry.Mesh.SetTriangles(_triangles, 0);
            entry.Mesh.RecalculateBounds();
            ShowNearby();
        }

        private void AddQuad(ChalkMark mark, Vector3 anchor)
        {
            Vector3 along = mark.Along.normalized;
            // Unity's frame is left-handed: along x normal is up as a viewer facing the wall sees it.
            Vector3 up = Vector3.Cross(along, mark.Normal);
            float half = mark.Size * 0.5f;
            Vector3 centre = mark.Position - anchor;
            Rect tile = ChalkMarks.TileRect(mark.Shape);
            int first = _vertices.Count;

            _vertices.Add(centre - along * half - up * half);
            _vertices.Add(centre - along * half + up * half);
            _vertices.Add(centre + along * half + up * half);
            _vertices.Add(centre + along * half - up * half);
            _uvs.Add(new Vector2(tile.xMin, tile.yMin));
            _uvs.Add(new Vector2(tile.xMin, tile.yMax));
            _uvs.Add(new Vector2(tile.xMax, tile.yMax));
            _uvs.Add(new Vector2(tile.xMax, tile.yMin));

            var color = new Color32((byte)(mark.Seed * 255f), 0, 0, 255);
            for (int i = 0; i < 4; i++)
            {
                _normals.Add(mark.Normal);
                _colors.Add(color);
            }

            _triangles.Add(first);
            _triangles.Add(first + 1);
            _triangles.Add(first + 2);
            _triangles.Add(first);
            _triangles.Add(first + 2);
            _triangles.Add(first + 3);
        }

        private RegionMesh NewRegionMesh(Vector2Int region)
        {
            Material material = _resources != null ? _resources.Chalk : null;
            if (material == null)
            {
                if (!_warned)
                {
                    Debug.LogWarning("[ChalkWall] No chalk material in ItemResources yet (needs Textures/Items/T_ChalkMarks.png and Tools/Labyrinth/Items/Build Item Assets); marks are kept but not shown.");
                    _warned = true;
                }

                return null;
            }

            var host = new GameObject("Chalk " + region.x + "," + region.y);
            host.transform.SetParent(transform, false);
            var mesh = new Mesh { name = "ChalkMarks" };
            mesh.MarkDynamic();
            host.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = host.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return new RegionMesh { Host = host, Mesh = mesh };
        }

        private void OnRegionChanged(RegionChange change)
        {
            ShowNearby();
        }

        // Only the player's region and its neighbours are built; the marks of a region further
        // away would hang in the air where its walls are not loaded.
        private void ShowNearby()
        {
            MazeWorld world = MazeWorld.Instance;
            Vector2Int here = world != null ? world.PlayerRegion : Vector2Int.zero;
            foreach (KeyValuePair<Vector2Int, RegionMesh> pair in _meshes)
            {
                Vector2Int d = pair.Key - here;
                bool near = Mathf.Abs(d.x) <= 1 && Mathf.Abs(d.y) <= 1;
                if (pair.Value.Host.activeSelf != near)
                {
                    pair.Value.Host.SetActive(near);
                }
            }
        }

        private void Shift(Vector3 offset)
        {
            foreach (RegionMesh entry in _meshes.Values)
            {
                entry.Host.transform.position += offset;
            }
        }
    }
}
