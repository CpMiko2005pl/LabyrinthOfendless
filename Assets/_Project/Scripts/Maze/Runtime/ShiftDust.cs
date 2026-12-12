using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Dust that the shaking ground knocks out of the walls near the viewer while the labyrinth
    /// shifts: small grey-brown puffs (the CC0 smoke card <c>smoke_04</c>) that start at a joint
    /// between the stones, sag down the face of the wall and thin out. The more the ground
    /// shakes, the more of them. One particle system in the space of its own object, which
    /// moves with the world when the origin shifts.
    /// </summary>
    internal sealed class ShiftDust : MonoBehaviour
    {
        private const int MaxParticles = 900;
        private const float Reach = 14f;
        private const float MinStrength = 0.18f;
        private const string TextureName = "smoke_04";
        private const string LitShader = "Universal Render Pipeline/Particles/Simple Lit";
        private const string FallbackShader = "Universal Render Pipeline/Particles/Unlit";

        private static readonly Color Tint = new Color(0.74f, 0.70f, 0.62f, 1f);

        private ParticleSystem _particles;
        private Material _material;
        private float _due;
        private uint _random = 0x9E3779B9u;

        public static ShiftDust Create(Transform parent)
        {
            var host = new GameObject("Shift dust");
            host.transform.SetParent(parent, false);
            ShiftDust dust = host.AddComponent<ShiftDust>();
            dust.Build();
            return dust;
        }

        /// <summary>Lets dust fall for <paramref name="deltaTime"/> seconds of a tremor of the given strength around the viewer.</summary>
        public void Tick(float strength, Vector3 viewer, float deltaTime)
        {
            if (_particles == null || strength < MinStrength || deltaTime <= 0f)
            {
                return;
            }

            // From a few puffs a second in the first swell to two dozen a second at the last: a cloud
            // that reads from ten metres in daylight, not a wisp seen only up close.
            _due += deltaTime * Mathf.Lerp(3f, 24f, (strength - MinStrength) / (1f - MinStrength));
            int budget = 6;
            while (_due >= 1f && budget-- > 0)
            {
                _due -= 1f;
                Puff(viewer, strength);
            }

            _due = Mathf.Min(_due, 1f);
        }

        private void Build()
        {
            _particles = gameObject.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = _particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = MaxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = 0.05f;
            main.startLifetime = 3.5f;

            ParticleSystem.EmissionModule emission = _particles.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = _particles.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = _particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(1f, 1f)));

            ParticleSystem.ColorOverLifetimeModule color = _particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.55f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;

            ParticleSystem.VelocityOverLifetimeModule drag = _particles.velocityOverLifetime;
            drag.enabled = false;
            ParticleSystem.LimitVelocityOverLifetimeModule limit = _particles.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0.6f;
            limit.dampen = 0.08f;

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = 2f;
            _material = MakeMaterial();
            renderer.sharedMaterial = _material;
            _particles.Play();
        }

        private static Material MakeMaterial()
        {
            Shader shader = Shader.Find(LitShader);
            if (shader == null)
            {
                shader = Shader.Find(FallbackShader);
            }

            if (shader == null)
            {
                return null;
            }

            var material = new Material(shader) { name = "Shift dust" };
            material.SetTexture("_BaseMap", Resources.Load<Texture2D>(TextureName));
            material.SetColor("_BaseColor", Tint);
            // Transparent, alpha blended, no depth writes.
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        private void Puff(Vector3 viewer, float strength)
        {
            float angle = Next01() * Mathf.PI * 2f;
            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 eye = viewer;
            if (!Physics.Raycast(eye, direction, out RaycastHit hit, Reach, GameLayers.WallMask, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            Vector3 normal = hit.normal;
            normal.y = 0f;
            if (normal.sqrMagnitude < 0.25f)
            {
                return;
            }

            normal.Normalize();
            Vector3 along = Vector3.Cross(Vector3.up, normal);
            // A joint somewhere between head height and the top of a low wall.
            Vector3 point = hit.point + normal * 0.12f + along * ((Next01() - 0.5f) * 1.6f);
            point.y = eye.y + Mathf.Lerp(-0.2f, 2.4f, Next01());

            int count = 2 + (int)(strength * 4f);
            for (int i = 0; i < count; i++)
            {
                var emit = new ParticleSystem.EmitParams
                {
                    position = point - transform.position + Vector3.down * (i * 0.35f) + along * ((Next01() - 0.5f) * 0.6f),
                    velocity = normal * Mathf.Lerp(0.05f, 0.25f, Next01()) + Vector3.down * Mathf.Lerp(0.15f, 0.45f, Next01())
                        + along * ((Next01() - 0.5f) * 0.12f),
                    startSize = Mathf.Lerp(0.9f, 1.7f, Next01()) * Mathf.Lerp(0.9f, 1.5f, strength),
                    startLifetime = Mathf.Lerp(2.6f, 4.2f, Next01()),
                    rotation = Next01() * 360f,
                    startColor = new Color(1f, 1f, 1f, Mathf.Lerp(0.6f, 0.9f, strength)),
                };
                _particles.Emit(emit, 1);
            }
        }

        private float Next01()
        {
            // xorshift: no garbage, no UnityEngine.Random state shared with the game.
            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;
            return (_random & 0xFFFFFF) / 16777216f;
        }

        private void OnEnable()
        {
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        private void OnDisable()
        {
            WorldEvents.OriginShifted -= OnOriginShifted;
        }

        private void OnOriginShifted(Vector3 offset)
        {
            transform.position += offset;
        }

        private void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
            }
        }
    }
}
