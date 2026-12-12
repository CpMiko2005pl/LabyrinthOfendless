using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Draws the rain around the camera with Labyrinth/Rain: one mesh of a few thousand streaks
    /// whose fall, wrap and turn to the camera all happen in the vertex shader, so the CPU only
    /// moves a few numbers each frame and the cost does not grow with the number of drops. How
    /// many drops fall follows the strength of the rain; the wind slants them. The mesh hangs
    /// on a renderer of its own rather than going through Graphics.RenderMesh: a queued draw is
    /// lost whenever the view is drawn outside the frame that queued it (the editor's Game view
    /// does that), a renderer is drawn every time.
    /// </summary>
    internal sealed class RainRenderer : IDisposable
    {
        /// <summary>Drops in the mesh; a downpour shows all of them.</summary>
        public const int DropCount = 7000;

        /// <summary>The box of rain: 22 m across, 16 m high, its middle 3 m above the eye.</summary>
        public const float BoxSize = 22f;
        public const float BoxHeight = 16f;
        public const float AboveCamera = 3f;

        /// <summary>Fall speed of a mid-sized drop, metres per second.</summary>
        public const float FallSpeed = 8.5f;

        /// <summary>How far a strong wind blows the drops sideways, metres per second.</summary>
        public const float WindSlant = 4.5f;

        private const float Shutter = 1f / 60f;

        private static readonly int s_mainTex = Shader.PropertyToID("_MainTex");
        private static readonly int s_box = Shader.PropertyToID("_RainBox");
        private static readonly int s_centre = Shader.PropertyToID("_RainCenter");
        private static readonly int s_offset = Shader.PropertyToID("_RainOffset");
        private static readonly int s_velocity = Shader.PropertyToID("_RainVelocity");
        private static readonly int s_amount = Shader.PropertyToID("_RainAmount");

        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly GameObject _host;
        private readonly MeshRenderer _renderer;
        private double _offsetX;
        private double _offsetY;
        private double _offsetZ;

        public RainRenderer(Transform parent, WeatherResources resources, RainOcclusion occlusion)
        {
            if (resources.RainShader == null)
            {
                Debug.LogError("[Weather] The shader " + WeatherResources.RainShaderName + " was not found: no rain is drawn.");
                return;
            }

            _material = new Material(resources.RainShader)
            {
                name = "LabyrinthRain",
                hideFlags = HideFlags.HideAndDontSave,
            };
            if (resources.RainStreaks != null)
            {
                _material.SetTexture(s_mainTex, resources.RainStreaks);
            }
            else
            {
                Debug.LogWarning("[Weather] No rain streak texture: run Tools/Labyrinth/Environment/Build Weather Assets.");
            }

            _material.SetVector(s_box, new Vector4(BoxSize, BoxHeight, AboveCamera, 0f));
            occlusion?.Bind(_material);
            _mesh = BuildMesh(DropCount, 1977u);

            _host = new GameObject("Rain");
            _host.transform.SetParent(parent, false);
            _host.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _host.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            SetUpRenderer(_renderer);
            _renderer.enabled = false;
        }

        /// <summary>A renderer for a weather effect: no shadows, no reflections, no motion vectors; the sky light through the ambient probe.</summary>
        internal static void SetUpRenderer(MeshRenderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // Off would hand the shader no ambient probe at all, and the sky light comes through it.
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            renderer.allowOcclusionWhenDynamic = false;
        }

        /// <summary>Drops drawn in the last frame (0 while it does not rain).</summary>
        public int VisibleDrops { get; private set; }

        /// <summary>The world-space wind the rain falls in, metres per second sideways, for a wind strength.</summary>
        public static Vector3 WindVelocity(Vector3 windDirection, float windStrength)
        {
            windDirection.y = 0f;
            return windDirection.normalized * (Mathf.Clamp(windStrength, 0f, 1.75f) * WindSlant);
        }

        /// <summary>The share of the drops that fall at a strength of rain, 0..1.</summary>
        public static float AmountFor(float rain)
        {
            return rain <= 0.005f ? 0f : Mathf.Clamp01(Mathf.Pow(rain, 0.85f));
        }

        /// <summary>
        /// Moves the rain on and draws it for <paramref name="camera"/>. No drop falls under a
        /// roof: the <see cref="RainOcclusion"/> handed in at the start says where they stop.
        /// </summary>
        public void Draw(Camera camera, float rain, Vector3 wind, float deltaTime)
        {
            VisibleDrops = 0;
            if (_material == null)
            {
                return;
            }

            var velocity = new Vector3(wind.x, -FallSpeed, wind.z);
            // Wrapped at four boxes: a whole number of boxes for each of the three speed classes.
            _offsetX = Wrap(_offsetX + velocity.x * deltaTime, BoxSize * 4.0);
            _offsetY = Wrap(_offsetY + velocity.y * deltaTime, BoxHeight * 4.0);
            _offsetZ = Wrap(_offsetZ + velocity.z * deltaTime, BoxSize * 4.0);

            float amount = AmountFor(rain);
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
            // Most of the box lies in front of the camera, where the drops are seen.
            Vector3 centre = view.position + forward * (BoxSize * 0.22f) + Vector3.up * AboveCamera;

            _material.SetVector(s_centre, centre);
            _material.SetVector(s_offset, new Vector4((float)_offsetX, (float)_offsetY, (float)_offsetZ, 0f));
            _material.SetVector(s_velocity, new Vector4(velocity.x, velocity.y, velocity.z, Shutter));
            _material.SetFloat(s_amount, amount);

            _renderer.bounds = new Bounds(centre, new Vector3(BoxSize + 4f, BoxHeight + 4f, BoxSize + 4f));
            if (!_renderer.enabled)
            {
                _renderer.enabled = true;
            }
            VisibleDrops = Mathf.RoundToInt(amount * DropCount);
        }

        public void Dispose()
        {
            if (_host != null)
            {
                UnityEngine.Object.Destroy(_host);
            }

            if (_mesh != null)
            {
                UnityEngine.Object.Destroy(_mesh);
            }

            if (_material != null)
            {
                UnityEngine.Object.Destroy(_material);
            }
        }

        private static double Wrap(double value, double period)
        {
            value %= period;
            return value < 0.0 ? value + period : value;
        }

        /// <summary>The mesh of <paramref name="count"/> streaks; see Shaders/LabyrinthRain.shader for the layout.</summary>
        internal static Mesh BuildMesh(int count, uint seed)
        {
            var random = new WeatherRandom(seed);
            var positions = new Vector3[count * 4];
            var corners = new Vector4[count * 4];
            var ranks = new Vector2[count * 4];
            var indices = new ushort[count * 6];
            for (int i = 0; i < count; i++)
            {
                var drop = new Vector3(random.NextFloat(), random.NextFloat(), random.NextFloat());
                float streak = random.NextFloat();
                float speed = random.NextFloat();
                float size = random.NextFloat();
                float rank = (i + 0.5f) / count;
                for (int c = 0; c < 4; c++)
                {
                    int v = i * 4 + c;
                    positions[v] = drop;
                    corners[v] = new Vector4(c == 1 || c == 2 ? 1f : 0f, c >= 2 ? 1f : 0f, streak, speed);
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
                name = "LabyrinthRainDrops",
                hideFlags = HideFlags.HideAndDontSave,
            };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, ranks);
            mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            // The shader places the drops around the camera; the renderer passes its own bounds.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            return mesh;
        }
    }
}
