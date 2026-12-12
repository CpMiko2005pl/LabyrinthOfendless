using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Stone dust that the shaking ground knocks out of the walls near the viewer while the
    /// labyrinth shifts. A thin stream trickles out of a joint, runs down the face of the wall
    /// and, where it reaches the floor, spreads out into a low, slow cloud. Light grey with no
    /// colour of its own: the scene's light and shadows tint it (URP Particles/Simple Lit with
    /// shadows received), nothing in it glows. Soft cards from <c>shift_dust_2x2</c> (built from
    /// the CC0 Unity Labs smoke flipbook by <c>Tools/vfx/shift_dust.py</c>). The more the ground
    /// shakes, the more streams. Two particle systems in the space of this object, which moves
    /// with the world when the origin shifts.
    /// </summary>
    internal sealed class ShiftDust : MonoBehaviour
    {
        private const int MaxFalling = 700;
        private const int MaxSettling = 420;
        private const int MaxPending = 48;
        private const float Reach = 14f;
        private const float MinStrength = 0.18f;
        private const float FallSpeedMin = 0.55f;
        private const float FallSpeedMax = 0.95f;
        private const string TextureName = "shift_dust_2x2";
        private const string LitShader = "Universal Render Pipeline/Particles/Simple Lit";
        private const string FallbackShader = "Universal Render Pipeline/Particles/Lit";

        // Light, unsaturated grey of crushed limestone; the light of the scene does the rest.
        private static readonly Color Tint = new Color(0.82f, 0.82f, 0.81f, 1f);

        private ParticleSystem _falling;
        private ParticleSystem _settling;
        private Material _material;
        private float _due;
        private uint _random = 0x9E3779B9u;

        // Clouds waiting for their stream to reach the floor, in the space of this object.
        private readonly Vector3[] _pendingAt = new Vector3[MaxPending];
        private readonly Vector3[] _pendingNormal = new Vector3[MaxPending];
        private readonly float[] _pendingDue = new float[MaxPending];
        private readonly float[] _pendingStrength = new float[MaxPending];
        private int _pending;

        /// <summary>True while a stream has yet to reach the floor (keep ticking after the tremor ends).</summary>
        public bool HasPending => _pending > 0;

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
            if (_falling == null || deltaTime <= 0f)
            {
                return;
            }

            SettlePending(deltaTime);
            if (strength < MinStrength)
            {
                return;
            }

            // From a few streams a second in the first swell to twenty at the last.
            _due += deltaTime * Mathf.Lerp(4f, 20f, (strength - MinStrength) / (1f - MinStrength));
            int budget = 5;
            while (_due >= 1f && budget-- > 0)
            {
                _due -= 1f;
                Stream(viewer, strength);
            }

            _due = Mathf.Min(_due, 1f);
        }

        private void Build()
        {
            _material = MakeMaterial();

            // Streams: small at the joint, widening as they run down the wall, gone at the floor.
            _falling = MakeSystem(gameObject, MaxFalling, _material,
                new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f)),
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.8f, 0.75f), new GradientAlphaKey(0f, 1f) },
                0f);

            // Clouds at the foot of the wall: low and wide, spreading out and slowing down.
            var low = new GameObject("Settling");
            low.transform.SetParent(transform, false);
            _settling = MakeSystem(low, MaxSettling, _material,
                new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.35f, 1f), new Keyframe(1f, 1.5f)),
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) },
                1.1f);
        }

        private static ParticleSystem MakeSystem(GameObject host, int max, Material material, AnimationCurve growth, GradientAlphaKey[] alpha, float drag)
        {
            ParticleSystem particles = host.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = 0f;
            main.startLifetime = 3f;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, growth);

            ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alpha);
            color.color = fade;

            ParticleSystem.LimitVelocityOverLifetimeModule limit = particles.limitVelocityOverLifetime;
            limit.enabled = drag > 0f;
            limit.limit = 10f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;

            // Four cards of the atlas, one picked at random per particle.
            ParticleSystem.TextureSheetAnimationModule sheet = particles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.999f);
            sheet.cycleCount = 1;

            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            // Half way to round normals: the side away from the sun dims, it does not go black.
            renderer.normalDirection = 0.5f;
            renderer.sortingFudge = 2f;
            renderer.sharedMaterial = material;
            particles.Play();
            return particles;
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
            material.SetColor("_EmissionColor", Color.black);
            material.DisableKeyword("_EMISSION");
            // Transparent, alpha blended, no depth writes, in the shadows of the walls.
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_ReceiveShadows", 1f);
            material.DisableKeyword("_RECEIVE_SHADOWS_OFF");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        private void Stream(Vector3 viewer, float strength)
        {
            // Mostly where the viewer looks (dust behind the back is never seen), now and then anywhere.
            float angle = Next01() * Mathf.PI * 2f;
            Camera eye = Camera.main;
            if (eye != null && Next01() < 0.75f)
            {
                Vector3 forward = eye.transform.forward;
                angle = Mathf.Atan2(forward.z, forward.x) + (Next01() - 0.5f) * 1.9f;
            }

            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            if (!Physics.Raycast(viewer, direction, out RaycastHit hit, Reach, GameLayers.WallMask, QueryTriggerInteraction.Ignore))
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
            Vector3 foot = hit.point + normal * 0.15f + along * ((Next01() - 0.5f) * 1.6f);
            float floor = Physics.Raycast(foot + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 6f, GameLayers.GroundMask, QueryTriggerInteraction.Ignore)
                ? ground.point.y
                : viewer.y - 1.6f;

            // A joint between knee and well over head height; the stream runs down to the floor.
            float height = Mathf.Lerp(0.9f, 2.9f, Next01());
            float speed = Mathf.Lerp(FallSpeedMin, FallSpeedMax, Next01());
            float fallTime = height / speed;
            Vector3 joint = new Vector3(foot.x, floor + height, foot.z) - transform.position;

            int count = 2 + (int)(strength * 3f);
            for (int i = 0; i < count; i++)
            {
                // Spread down the first stretch so the stream reads as a trickle, not one puff.
                float drop = Mathf.Min(i * 0.3f, height * 0.5f);
                var emit = new ParticleSystem.EmitParams
                {
                    position = joint + Vector3.down * drop + along * ((Next01() - 0.5f) * 0.15f),
                    velocity = Vector3.down * speed + normal * Mathf.Lerp(0.02f, 0.08f, Next01()) + along * ((Next01() - 0.5f) * 0.06f),
                    startSize = Mathf.Lerp(0.4f, 0.65f, Next01()) * Mathf.Lerp(0.9f, 1.25f, strength),
                    startLifetime = (height - drop) / speed + 0.2f,
                    rotation = Next01() * 360f,
                    startColor = new Color(1f, 1f, 1f, Mathf.Lerp(0.45f, 0.7f, strength)),
                };
                _falling.Emit(emit, 1);
            }

            if (_pending < MaxPending)
            {
                _pendingAt[_pending] = new Vector3(foot.x, floor + 0.2f, foot.z) - transform.position;
                _pendingNormal[_pending] = normal;
                _pendingDue[_pending] = fallTime * 0.85f;
                _pendingStrength[_pending] = strength;
                _pending++;
            }
        }

        private void SettlePending(float deltaTime)
        {
            for (int p = _pending - 1; p >= 0; p--)
            {
                _pendingDue[p] -= deltaTime;
                if (_pendingDue[p] > 0f)
                {
                    continue;
                }

                Settle(_pendingAt[p], _pendingNormal[p], _pendingStrength[p]);
                _pending--;
                _pendingAt[p] = _pendingAt[_pending];
                _pendingNormal[p] = _pendingNormal[_pending];
                _pendingDue[p] = _pendingDue[_pending];
                _pendingStrength[p] = _pendingStrength[_pending];
            }
        }

        private void Settle(Vector3 at, Vector3 normal, float strength)
        {
            Vector3 along = Vector3.Cross(Vector3.up, normal);
            int count = 2 + (int)(strength * 2f);
            for (int i = 0; i < count; i++)
            {
                float side = (Next01() - 0.5f) * 2f;
                var emit = new ParticleSystem.EmitParams
                {
                    position = at + along * (side * 0.3f) + normal * (Next01() * 0.2f),
                    velocity = normal * Mathf.Lerp(0.35f, 0.75f, Next01()) + along * (side * 0.45f) + Vector3.up * Mathf.Lerp(0.02f, 0.1f, Next01()),
                    startSize = Mathf.Lerp(0.8f, 1.3f, Next01()) * Mathf.Lerp(0.9f, 1.3f, strength),
                    startLifetime = Mathf.Lerp(3.5f, 5.5f, Next01()),
                    rotation = Next01() * 360f,
                    startColor = new Color(1f, 1f, 1f, Mathf.Lerp(0.45f, 0.7f, strength)),
                };
                _settling.Emit(emit, 1);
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
