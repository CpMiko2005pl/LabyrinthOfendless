using System;
using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Draws a few dry leaves falling and blowing around the camera with
    /// Labyrinth/FallingLeaves: one mesh of a few hundred small quads whose fall, drift, flutter
    /// and tumble all happen in the vertex shader, like the rain, so the CPU only moves a few
    /// numbers each frame and allocates nothing. How many leaves fly follows the land (the
    /// Dead Forest has them, faded in with the land) and the wind; rain beats most of them
    /// down. No leaf falls under a roof (<see cref="RainOcclusion"/>).
    /// </summary>
    internal sealed class LeafFallRenderer : IDisposable
    {
        /// <summary>Leaves in the mesh; a strong wind in the forest shows all of them.</summary>
        public const int LeafCount = 320;

        /// <summary>The box of leaves: 20 m across, 11 m high, its middle 2.5 m above the eye.</summary>
        public const float BoxSize = 20f;
        public const float BoxHeight = 11f;
        public const float AboveCamera = 2.5f;

        /// <summary>How fast a dry leaf sinks through still air, metres per second.</summary>
        public const float FallSpeed = 0.85f;

        /// <summary>How fast a strong wind carries the leaves, metres per second.</summary>
        public const float WindDrift = 2.6f;

        private static readonly int s_mainTex = Shader.PropertyToID("_MainTex");
        private static readonly int s_size = Shader.PropertyToID("_LeafSize");
        private static readonly int s_cells = Shader.PropertyToID("_AtlasCells");
        private static readonly int s_cutoff = Shader.PropertyToID("_Cutoff");
        private static readonly int s_box = Shader.PropertyToID("_LeafBox");
        private static readonly int s_centre = Shader.PropertyToID("_LeafCenter");
        private static readonly int s_offset = Shader.PropertyToID("_LeafOffset");
        private static readonly int s_amount = Shader.PropertyToID("_LeafAmount");

        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly GameObject _host;
        private readonly MeshRenderer _renderer;
        private double _offsetX;
        private double _offsetY;
        private double _offsetZ;

        public LeafFallRenderer(Transform parent, WeatherResources resources, RainOcclusion occlusion)
            : this(parent, resources, occlusion, resources.FallingLeaves, 4f, new Vector2(0.16f, 0.28f), 0.45f, "Falling Leaves")
        {
        }

        /// <summary>
        /// The same falling-things path with another atlas: the ash of Popielisko (a 2 x 2
        /// atlas of small, soft flakes) rides on it beside the leaves.
        /// </summary>
        public LeafFallRenderer(Transform parent, WeatherResources resources, RainOcclusion occlusion,
            Texture2D atlas, float atlasCells, Vector2 sizeRange, float cutoff, string name)
        {
            if (resources.LeafShader == null)
            {
                Debug.LogError("[Weather] The shader " + WeatherResources.LeafShaderName + " was not found: no leaves fall.");
                return;
            }

            _material = new Material(resources.LeafShader)
            {
                name = "Labyrinth" + name.Replace(" ", string.Empty),
                hideFlags = HideFlags.HideAndDontSave,
            };
            if (atlas != null)
            {
                _material.SetTexture(s_mainTex, atlas);
            }
            else
            {
                Debug.LogWarning("[Weather] No texture for " + name + ": run Tools/Labyrinth/Environment/Build Weather Assets.");
            }

            _material.SetVector(s_size, new Vector4(sizeRange.x, sizeRange.y, 0f, 0f));
            _material.SetFloat(s_cells, atlasCells);
            _material.SetFloat(s_cutoff, cutoff);
            _material.SetVector(s_box, new Vector4(BoxSize, BoxHeight, AboveCamera, 0f));
            occlusion?.Bind(_material);
            _mesh = BuildMesh(LeafCount, 2026u);

            _host = new GameObject(name);
            _host.transform.SetParent(parent, false);
            _host.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _host.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            RainRenderer.SetUpRenderer(_renderer);
            _renderer.enabled = false;
        }

        /// <summary>Leaves drawn in the last frame (0 where none fall).</summary>
        public int VisibleLeaves { get; private set; }

        /// <summary>
        /// The share of the leaves that fly: the land's share (faded with the land), more in a
        /// strong wind, fewer in the rain, which beats them down.
        /// </summary>
        public static float AmountFor(float land, float rain, float wind)
        {
            if (land <= 0.005f)
            {
                return 0f;
            }

            return Mathf.Clamp01(land * (0.4f + 0.6f * Mathf.Clamp01(wind)) * (1f - 0.65f * Mathf.Clamp01(rain)));
        }

        /// <summary>The world-space drift of the leaves for a wind, metres per second.</summary>
        public static Vector3 WindVelocity(Vector3 windDirection, float windStrength)
        {
            windDirection.y = 0f;
            return windDirection.normalized * (Mathf.Clamp(windStrength, 0f, 1.75f) * WindDrift);
        }

        /// <summary>Moves the leaves on and draws them for <paramref name="camera"/>.</summary>
        public void Draw(Camera camera, float amount, Vector3 wind, float deltaTime)
        {
            VisibleLeaves = 0;
            if (_material == null)
            {
                return;
            }

            // Wrapped at four boxes: a whole number of boxes for each of the three speed classes.
            _offsetX = Wrap(_offsetX + wind.x * deltaTime, BoxSize * 4.0);
            _offsetY = Wrap(_offsetY - FallSpeed * deltaTime, BoxHeight * 4.0);
            _offsetZ = Wrap(_offsetZ + wind.z * deltaTime, BoxSize * 4.0);

            if (amount <= 0f || camera == null)
            {
                if (_renderer.enabled)
                {
                    _renderer.enabled = false;
                }

                return;
            }

            Transform view = camera.transform;
            Vector3 forward = view.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 centre = view.position + forward * (BoxSize * 0.2f) + Vector3.up * AboveCamera;

            _material.SetVector(s_centre, centre);
            _material.SetVector(s_offset, new Vector4((float)_offsetX, (float)_offsetY, (float)_offsetZ, 0f));
            _material.SetFloat(s_amount, amount);
            _renderer.bounds = new Bounds(centre, new Vector3(BoxSize + 2f, BoxHeight + 2f, BoxSize + 2f));
            if (!_renderer.enabled)
            {
                _renderer.enabled = true;
            }

            VisibleLeaves = Mathf.RoundToInt(amount * LeafCount);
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

            if (_material != null)
            {
                WeatherResources.Release(_material);
            }
        }

        private static double Wrap(double value, double period)
        {
            value %= period;
            return value < 0.0 ? value + period : value;
        }

        /// <summary>The mesh of <paramref name="count"/> leaves; see Shaders/LabyrinthFallingLeaves.shader for the layout.</summary>
        internal static Mesh BuildMesh(int count, uint seed)
        {
            var random = new WeatherRandom(seed);
            var positions = new Vector3[count * 4];
            var corners = new Vector4[count * 4];
            var ranks = new Vector2[count * 4];
            var indices = new ushort[count * 6];
            for (int i = 0; i < count; i++)
            {
                var leaf = new Vector3(random.NextFloat(), random.NextFloat(), random.NextFloat());
                float tile = random.NextFloat();
                float phase = random.NextFloat();
                float size = random.NextFloat();
                float rank = (i + 0.5f) / count;
                for (int c = 0; c < 4; c++)
                {
                    int v = i * 4 + c;
                    positions[v] = leaf;
                    corners[v] = new Vector4(c == 1 || c == 2 ? 1f : 0f, c >= 2 ? 1f : 0f, tile, phase);
                    ranks[v] = new Vector2(rank, size);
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
                name = "LabyrinthFallingLeaves",
                hideFlags = HideFlags.HideAndDontSave,
            };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, ranks);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            return mesh;
        }
    }
}
