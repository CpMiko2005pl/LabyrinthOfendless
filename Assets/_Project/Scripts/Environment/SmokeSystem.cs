using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Smoke over the labyrinth (DESIGN 3.4): a column over every burning fire pit near the
    /// player, so camps give themselves away above the walls, and the tall plumes of a few far
    /// fires on the horizon. Both are one mesh of camera-facing puffs animated entirely in
    /// Labyrinth/Smoke; this class only picks the places and hands each column its numbers.
    /// The far fires come from a grid over the absolute world position, so they stay put
    /// across origin shifts and are the same for the same seed. Each column is a renderer from a
    /// small pool (see <see cref="RainRenderer"/> for why not Graphics.RenderMesh).
    /// </summary>
    internal sealed class SmokeSystem : IDisposable
    {
        /// <summary>Columns over fire pits further than this are not drawn, metres.</summary>
        public const float ColumnRange = 700f;

        /// <summary>At most this many fire columns at once, nearest first.</summary>
        public const int MaxColumns = 12;

        /// <summary>Puffs in one column.</summary>
        public const int PuffsPerColumn = 30;

        /// <summary>Side of one cell of the far-fire grid, metres.</summary>
        public const float PlumeCell = 640f;

        /// <summary>Share of the grid cells that hold a burning far fire.</summary>
        public const float PlumeChance = 0.3f;

        /// <summary>Far plumes are drawn between these distances, metres.</summary>
        public const float PlumeNear = 240f;
        public const float PlumeFar = 1300f;

        private static readonly int s_mainTex = Shader.PropertyToID("_MainTex");
        private static readonly int s_flipbook = Shader.PropertyToID("_Flipbook");
        private static readonly int s_smoke = Shader.PropertyToID("_Smoke");
        private static readonly int s_motion = Shader.PropertyToID("_SmokeMotion");
        private static readonly int s_wind = Shader.PropertyToID("_SmokeWind");
        private static readonly int s_color = Shader.PropertyToID("_SmokeColor");
        private static readonly int s_glow = Shader.PropertyToID("_SmokeGlow");
        private static readonly int s_softness = Shader.PropertyToID("_Softness");
        private static readonly int s_nearFade = Shader.PropertyToID("_NearFade");

        private readonly Mesh _mesh;
        private readonly Material _columnMaterial;
        private readonly Material _plumeMaterial;
        private const int MaxPlumes = 16;

        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly GameObject _host;
        private readonly MeshRenderer[] _pool = new MeshRenderer[MaxColumns + MaxPlumes];
        private int _used;
        private readonly List<Vector3> _fires = new List<Vector3>(MaxColumns * 2);
        private readonly List<Vector4> _plumes = new List<Vector4>(16);
        private int _seed;

        public SmokeSystem(Transform parent, WeatherResources resources)
        {
            if (resources.SmokeShader == null)
            {
                Debug.LogError("[Weather] The shader " + WeatherResources.SmokeShaderName + " was not found: no smoke is drawn.");
                return;
            }

            _mesh = BuildMesh(PuffsPerColumn, 4242u);

            _columnMaterial = new Material(resources.SmokeShader) { name = "LabyrinthSmokeColumn", hideFlags = HideFlags.HideAndDontSave };
            if (resources.SmokeFlipbook != null)
            {
                _columnMaterial.SetTexture(s_mainTex, resources.SmokeFlipbook);
            }

            _columnMaterial.SetVector(s_flipbook, new Vector4(8f, 8f, 1f, 0f));
            _columnMaterial.SetColor(s_color, new Color(0.56f, 0.56f, 0.57f, 0.45f));
            _columnMaterial.SetColor(s_glow, new Color(1.5f, 0.52f, 0.14f, 2.2f));
            _columnMaterial.SetFloat(s_softness, 1.2f);
            _columnMaterial.SetFloat(s_nearFade, 2f);

            _plumeMaterial = new Material(resources.SmokeShader) { name = "LabyrinthSmokePlume", hideFlags = HideFlags.HideAndDontSave };
            if (resources.SmokePuffs != null)
            {
                _plumeMaterial.SetTexture(s_mainTex, resources.SmokePuffs);
            }

            _plumeMaterial.SetVector(s_flipbook, new Vector4(2f, 2f, 0f, 0f));
            // Soot from something big burning: darker than the grey of a camp fire.
            _plumeMaterial.SetColor(s_color, new Color(0.30f, 0.29f, 0.28f, 0.5f));
            _plumeMaterial.SetFloat(s_softness, 8f);
            _plumeMaterial.SetFloat(s_nearFade, 20f);

            _host = new GameObject("Smoke");
            _host.transform.SetParent(parent, false);
            for (int i = 0; i < _pool.Length; i++)
            {
                var column = new GameObject("SmokeColumn" + i);
                column.transform.SetParent(_host.transform, false);
                column.AddComponent<MeshFilter>().sharedMesh = _mesh;
                MeshRenderer renderer = column.AddComponent<MeshRenderer>();
                RainRenderer.SetUpRenderer(renderer);
                renderer.enabled = false;
                _pool[i] = renderer;
            }
        }

        /// <summary>Fire columns drawn in the last frame.</summary>
        public int ColumnsDrawn { get; private set; }

        /// <summary>Far plumes drawn in the last frame.</summary>
        public int PlumesDrawn { get; private set; }

        /// <summary>Sets the seed of the world, which places the far fires.</summary>
        public void SetSeed(int seed)
        {
            _seed = seed;
        }

        /// <summary>
        /// Draws the smoke for <paramref name="camera"/>. <paramref name="wind"/> is the wind as
        /// direction times strength; <paramref name="darkness"/> 0 by day, 1 at night, brings out
        /// the glow of far fires; <paramref name="rain"/> beats the columns down a little.
        /// </summary>
        public void Draw(Camera camera, Vector3 wind, float darkness, float rain)
        {
            ColumnsDrawn = 0;
            PlumesDrawn = 0;
            if (_mesh == null)
            {
                return;
            }

            int used = _used;
            _used = 0;
            if (camera != null)
            {
                Vector3 eye = camera.transform.position;
                DrawColumns(camera, eye, wind, rain);
                DrawPlumes(camera, eye, wind, darkness, rain);
            }

            for (int i = _used; i < used; i++)
            {
                _pool[i].enabled = false;
            }
        }

        private void DrawColumns(Camera camera, Vector3 eye, Vector3 wind, float rain)
        {
            IReadOnlyList<Vector3> fires = WorldProps.LitFires;
            _fires.Clear();
            for (int i = 0; i < fires.Count; i++)
            {
                Vector3 fire = fires[i];
                if ((fire - eye).sqrMagnitude <= ColumnRange * ColumnRange)
                {
                    _fires.Add(fire);
                }
            }

            if (_fires.Count == 0)
            {
                return;
            }

            if (_fires.Count > MaxColumns)
            {
                SortByDistance(_fires, eye);
            }

            // Rain keeps the smoke low and thin; a strong wind lays it over. Tall enough to
            // stand well clear of the walls (12 m and more) from hundreds of metres away.
            float height = Mathf.Lerp(42f, 28f, rain);
            float opacity = Mathf.Lerp(0.55f, 0.42f, rain);
            int count = Mathf.Min(_fires.Count, MaxColumns);
            for (int i = 0; i < count; i++)
            {
                Vector3 fire = _fires[i];
                // Seeded by the absolute place, so a column keeps its look when the origin shifts.
                Vector3 absolute = WorldOrigin.ToAbsolute(fire);
                float seed = Hash01(Mathf.RoundToInt(absolute.x * 10f) * 73856093 ^ Mathf.RoundToInt(absolute.z * 10f) * 19349663);
                _block.Clear();
                _block.SetVector(s_smoke, new Vector4(height * Mathf.Lerp(0.85f, 1.15f, seed), 0.9f, 13f, opacity));
                _block.SetVector(s_motion, new Vector4(Mathf.Lerp(22f, 28f, seed), 0.55f, seed * 17f, 1f));
                _block.SetVector(s_wind, wind);
                Submit(camera, _columnMaterial, fire + Vector3.up * 0.35f, height + 10f);
                ColumnsDrawn++;
            }
        }

        private void DrawPlumes(Camera camera, Vector3 eye, Vector3 wind, float darkness, float rain)
        {
            FindPlumes(WorldOrigin.ToAbsolute(eye), _seed, _plumes);
            if (_plumes.Count == 0)
            {
                return;
            }

            Vector3 offset = WorldOrigin.Offset;
            for (int i = 0; i < _plumes.Count && i < MaxPlumes; i++)
            {
                Vector4 plume = _plumes[i];
                Vector3 position = new Vector3(plume.x, 0f, plume.z) - offset;
                float seed = plume.w;
                float height = Mathf.Lerp(160f, 230f, seed) * Mathf.Lerp(1f, 0.8f, rain);
                _block.Clear();
                _block.SetVector(s_smoke, new Vector4(height, 12f, Mathf.Lerp(70f, 100f, seed), Mathf.Lerp(0.7f, 0.56f, rain)));
                _block.SetVector(s_motion, new Vector4(Mathf.Lerp(60f, 85f, seed), 0.3f, seed * 23f, 1.4f));
                _block.SetVector(s_wind, wind);
                // The fire below lights its smoke from under the walls, seen best at night.
                _block.SetColor(s_glow, new Color(1.2f, 0.42f, 0.12f, 35f) * Mathf.Lerp(0.05f, 0.8f, darkness));
                Submit(camera, _plumeMaterial, position, height + 40f);
                PlumesDrawn++;
            }
        }

        private void Submit(Camera camera, Material material, Vector3 basePosition, float height)
        {
            if (_used >= _pool.Length)
            {
                return;
            }

            MeshRenderer renderer = _pool[_used++];
            renderer.transform.position = basePosition;
            if (renderer.sharedMaterial != material)
            {
                renderer.sharedMaterial = material;
            }

            renderer.SetPropertyBlock(_block);
            renderer.bounds = new Bounds(basePosition + Vector3.up * (height * 0.5f), new Vector3(height * 1.2f, height, height * 1.2f));
            if (!renderer.enabled)
            {
                renderer.enabled = true;
            }
        }

        /// <summary>
        /// The far fires around an absolute position: xyz their absolute place on the ground, w a
        /// random number of their own. At most one per grid cell, only those between
        /// <see cref="PlumeNear"/> and <see cref="PlumeFar"/>.
        /// </summary>
        internal static void FindPlumes(Vector3 absoluteEye, int seed, List<Vector4> result)
        {
            result.Clear();
            int cellX = Mathf.FloorToInt(absoluteEye.x / PlumeCell);
            int cellZ = Mathf.FloorToInt(absoluteEye.z / PlumeCell);
            int reach = Mathf.CeilToInt(PlumeFar / PlumeCell);
            for (int dz = -reach; dz <= reach; dz++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int x = cellX + dx;
                    int z = cellZ + dz;
                    int hash = seed ^ (x * 73856093) ^ (z * 19349663) ^ 0x5bd1e995;
                    if (Hash01(hash) >= PlumeChance)
                    {
                        continue;
                    }

                    float px = (x + 0.15f + 0.7f * Hash01(hash * 31 + 7)) * PlumeCell;
                    float pz = (z + 0.15f + 0.7f * Hash01(hash * 17 + 3)) * PlumeCell;
                    float distance = new Vector2(px - absoluteEye.x, pz - absoluteEye.z).magnitude;
                    if (distance < PlumeNear || distance > PlumeFar)
                    {
                        continue;
                    }

                    result.Add(new Vector4(px, 0f, pz, Hash01(hash * 13 + 11)));
                }
            }
        }

        public void Dispose()
        {
            if (_host != null)
            {
                WeatherResources.Release(_host);
            }

            if (_mesh != null)
            {
                WeatherResources.Release(_mesh);
            }

            if (_columnMaterial != null)
            {
                WeatherResources.Release(_columnMaterial);
            }

            if (_plumeMaterial != null)
            {
                WeatherResources.Release(_plumeMaterial);
            }
        }

        // Insertion sort, nearest first: a dozen or two entries, and no allocation for a comparer.
        private static void SortByDistance(List<Vector3> points, Vector3 from)
        {
            for (int i = 1; i < points.Count; i++)
            {
                Vector3 point = points[i];
                float distance = (point - from).sqrMagnitude;
                int j = i - 1;
                while (j >= 0 && (points[j] - from).sqrMagnitude > distance)
                {
                    points[j + 1] = points[j];
                    j--;
                }

                points[j + 1] = point;
            }
        }

        private static float Hash01(int value)
        {
            uint x = (uint)value;
            x ^= x >> 16;
            x *= 0x7feb352du;
            x ^= x >> 15;
            x *= 0x846ca68bu;
            x ^= x >> 16;
            return (x >> 8) * (1f / 16777216f);
        }

        /// <summary>The mesh of one column of <paramref name="puffs"/>; see Shaders/LabyrinthSmoke.shader for the layout.</summary>
        internal static Mesh BuildMesh(int puffs, uint seed)
        {
            var random = new WeatherRandom(seed);
            var positions = new Vector3[puffs * 4];
            var corners = new Vector4[puffs * 4];
            var randoms = new Vector2[puffs * 4];
            var indices = new ushort[puffs * 6];
            for (int i = 0; i < puffs; i++)
            {
                float place = (i + random.Range(0.1f, 0.9f)) / puffs;
                float own = random.NextFloat();
                var extra = new Vector2(random.NextFloat(), random.NextFloat());
                for (int c = 0; c < 4; c++)
                {
                    int v = i * 4 + c;
                    positions[v] = Vector3.zero;
                    corners[v] = new Vector4(c == 1 || c == 2 ? 1f : 0f, c >= 2 ? 1f : 0f, place, own);
                    randoms[v] = extra;
                }

                int vertex = i * 4;
                int index = i * 6;
                indices[index] = (ushort)vertex;
                indices[index + 1] = (ushort)(vertex + 2);
                indices[index + 2] = (ushort)(vertex + 1);
                indices[index + 3] = (ushort)vertex;
                indices[index + 4] = (ushort)(vertex + 3);
                indices[index + 5] = (ushort)(vertex + 2);
            }

            var mesh = new Mesh
            {
                name = "LabyrinthSmokeColumn",
                hideFlags = HideFlags.HideAndDontSave,
            };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, randoms);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.up * 100f, Vector3.one * 400f);
            return mesh;
        }
    }
}
