using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Items
{
    /// <summary>
    /// A thrown flare (DESIGN 4.3): it lands and burns <see cref="FlareModel.BurnSeconds"/> with a
    /// hard red light, a jet of flame, sparks and a column of smoke lit red from below, then
    /// lies spent for a while and goes back to the pool of <see cref="PlayerThrowing"/>. While it
    /// burns its light takes a slot of the fire lights (<see cref="FireLightBudget"/>).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RoadFlare : MonoBehaviour
    {
        /// <summary>Half the length of the flare along its local X axis, metres.</summary>
        public const float HalfLength = 0.13f;

        /// <summary>Radius of the tube, metres.</summary>
        public const float TubeRadius = 0.016f;

        /// <summary>
        /// Which end burns: +1 the +X end of the mesh, -1 the -X end. The cap is modelled on
        /// Blender's -X end, which the FBX import turns to Unity's +X, so the -X end burns.
        /// </summary>
        public const float BurningEnd = -1f;

        // A spent flare stays on the ground this long before it is cleared away.
        private const float SpentSeconds = 30f;
        private const float SmokeFadeSeconds = 7f;
        private const int SmokePuffs = 26;

        private static readonly int s_smoke = Shader.PropertyToID("_Smoke");
        private static readonly int s_motion = Shader.PropertyToID("_SmokeMotion");
        private static readonly int s_wind = Shader.PropertyToID("_SmokeWind");
        private static readonly int s_glow = Shader.PropertyToID("_SmokeGlow");
        private static readonly int s_intensity = Shader.PropertyToID("_Intensity");

        private static Mesh s_flameMesh;
        private static Mesh s_smokeMesh;
        private static PhysicsMaterial s_material;

        private Rigidbody _body;
        private CapsuleCollider _collider;
        private Transform _tip;
        private Light _light;
        private MeshRenderer _flame;
        private ParticleSystem _sparks;
        private AudioSource _audio;
        private Transform _smoke;
        private MeshRenderer _smokeRenderer;
        private MaterialPropertyBlock _smokeBlock;
        private MaterialPropertyBlock _flameBlock;
        private float _seed;
        private bool _reserved;
        private bool _shadows;

        /// <summary>Seconds since it was struck; negative while stowed.</summary>
        public float Age { get; private set; } = -1f;

        /// <summary>True while it burns.</summary>
        public bool Burning => Age >= 0f && Age < FlareModel.BurnSeconds;

        /// <summary>True from the throw until it is cleared away.</summary>
        public bool InUse => Age >= 0f;

        /// <summary>Strength of the burn right now, 0..1.</summary>
        public float Strength { get; private set; }

        /// <summary>Where the flame is, in the world.</summary>
        public Vector3 FlamePosition => _tip.position;

        /// <summary>Builds a pooled flare under <paramref name="parent"/>; it starts hidden.</summary>
        public static RoadFlare Create(Transform parent, ItemResources resources, float seed)
        {
            Pickup pickup = Pickup.Create(parent, SupplyKind.Flare);
            pickup.name = "RoadFlare";
            pickup.Loose = true;
            GameObject root = pickup.gameObject;
            // A burning or burnt flare is not a find.
            root.GetComponent<BoxCollider>().enabled = false;

            var flare = root.AddComponent<RoadFlare>();
            flare._seed = seed;

            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = Vector3.up * TubeRadius;
            flare._collider = body.AddComponent<CapsuleCollider>();
            flare._collider.direction = 0;
            flare._collider.radius = TubeRadius;
            flare._collider.height = HalfLength * 2f;
            if (s_material == null)
            {
                s_material = new PhysicsMaterial("RoadFlare") { bounciness = 0.12f, dynamicFriction = 0.6f, staticFriction = 0.8f };
            }

            flare._collider.sharedMaterial = s_material;

            flare._body = root.GetComponent<Rigidbody>();
            flare._body.mass = 0.2f;
            flare._body.angularDamping = 0.6f;
            flare._body.interpolation = RigidbodyInterpolation.Interpolate;
            flare._body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var tip = new GameObject("Flame");
            tip.transform.SetParent(root.transform, false);
            tip.transform.localPosition = new Vector3(BurningEnd * (HalfLength + 0.01f), TubeRadius, 0f);
            flare._tip = tip.transform;

            flare._light = tip.AddComponent<Light>();
            flare._light.type = LightType.Point;
            flare._light.color = FlareModel.LightColor;
            flare._light.range = FlareModel.LightRange;
            flare._light.intensity = 0f;
            flare._light.shadows = LightShadows.None;
            flare._light.shadowStrength = 0.9f;
            flare._light.shadowNearPlane = 0.1f;
            flare._light.renderMode = LightRenderMode.ForcePixel;
            flare._light.enabled = false;

            if (resources.FlareFlame != null)
            {
                flare._flame = tip.AddComponent<MeshRenderer>();
                tip.AddComponent<MeshFilter>().sharedMesh = FlameMesh();
                flare._flame.sharedMaterial = resources.FlareFlame;
                flare._flame.shadowCastingMode = ShadowCastingMode.Off;
                flare._flame.receiveShadows = false;
                flare._flame.lightProbeUsage = LightProbeUsage.Off;
                flare._flame.enabled = false;
                flare._flameBlock = new MaterialPropertyBlock();
            }

            if (resources.FlareSparks != null)
            {
                flare._sparks = BuildSparks(tip.transform, resources.FlareSparks);
            }

            flare._audio = tip.AddComponent<AudioSource>();
            flare._audio.playOnAwake = false;
            flare._audio.loop = true;
            flare._audio.clip = resources.FlareBurn;
            flare._audio.spatialBlend = 1f;
            flare._audio.rolloffMode = AudioRolloffMode.Logarithmic;
            flare._audio.minDistance = 2f;
            flare._audio.maxDistance = 35f;
            flare._audio.dopplerLevel = 0f;

            if (resources.FlareSmoke != null)
            {
                // The smoke rises straight up whatever way the flare lies, so it is not a child of it.
                var smoke = new GameObject("FlareSmoke");
                smoke.transform.SetParent(parent, false);
                smoke.AddComponent<MeshFilter>().sharedMesh = SmokeMesh();
                flare._smokeRenderer = smoke.AddComponent<MeshRenderer>();
                flare._smokeRenderer.sharedMaterial = resources.FlareSmoke;
                flare._smokeRenderer.shadowCastingMode = ShadowCastingMode.Off;
                flare._smokeRenderer.receiveShadows = false;
                flare._smokeRenderer.lightProbeUsage = LightProbeUsage.Off;
                flare._smokeRenderer.enabled = false;
                flare._smokeBlock = new MaterialPropertyBlock();
                flare._smoke = smoke.transform;
            }

            root.SetActive(false);
            return flare;
        }

        /// <summary>Throws the flare, already burning, from <paramref name="position"/>.</summary>
        public void Launch(Vector3 position, Vector3 velocity, Collider thrower, bool shadows)
        {
            gameObject.SetActive(true);
            _body.isKinematic = false;
            _body.position = position;
            transform.position = position;
            // Thrown end over end, roughly along the throw.
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            Quaternion facing = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat) : Quaternion.identity;
            _body.rotation = facing * Quaternion.Euler(0f, 90f, 0f);
            transform.rotation = _body.rotation;
            _body.linearVelocity = velocity;
            _body.angularVelocity = transform.forward * 9f + Random.insideUnitSphere * 2f;
            if (thrower != null)
            {
                Physics.IgnoreCollision(_collider, thrower, true);
            }

            Age = 0f;
            Strength = 0f;
            _shadows = shadows;
            FireLightBudget.Reserve(shadows);
            _reserved = true;
            _light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            _light.enabled = true;
            if (_flame != null) _flame.enabled = true;
            if (_smokeRenderer != null) _smokeRenderer.enabled = true;
            if (_sparks != null) _sparks.Play(true);
            if (_audio.clip != null)
            {
                _audio.time = Random.Range(0f, _audio.clip.length * 0.5f);
                _audio.Play();
            }
        }

        /// <summary>Puts the flare away, giving back its light.</summary>
        public void Stow()
        {
            GiveBackLight();
            Age = -1f;
            Strength = 0f;
            if (_sparks != null) _sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_smokeRenderer != null) _smokeRenderer.enabled = false;
            _audio.Stop();
            if (!_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }

            gameObject.SetActive(false);
        }

        /// <summary>Moves the flare with the world when the origin shifts.</summary>
        public void Shift(Vector3 offset)
        {
            transform.position += offset;
            _body.position += offset;
            if (_smoke != null) _smoke.position += offset;
        }

        /// <summary>Advances the burn; called by <see cref="PlayerThrowing"/> once a frame.</summary>
        public void Tick(float deltaTime, Vector3 wind)
        {
            if (Age < 0f)
            {
                return;
            }

            Age += deltaTime;
            float flicker = Mathf.PerlinNoise(_seed, Age * 9f) * 0.7f + Mathf.PerlinNoise(_seed + 7.3f, Age * 23f) * 0.3f;
            Strength = FlareModel.Strength(Age, flicker);

            if (Burning)
            {
                _light.intensity = FlareModel.LightIntensity * Strength;
                if (_flameBlock != null)
                {
                    _flameBlock.SetFloat(s_intensity, 0.6f + 0.6f * Strength);
                    _flame.SetPropertyBlock(_flameBlock);
                }

                _audio.volume = Mathf.Clamp01(0.2f + 0.8f * Strength);
            }
            else if (_reserved)
            {
                // Burnt out: dark, quiet, only the last smoke still rising.
                GiveBackLight();
                if (_flame != null) _flame.enabled = false;
                if (_sparks != null) _sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                _audio.Stop();
            }

            UpdateSmoke(wind);

            if (Age > FlareModel.BurnSeconds + SpentSeconds)
            {
                Stow();
            }
        }

        private void FixedUpdate()
        {
            // Once it lies still it no longer needs physics.
            if (!_body.isKinematic && Age > 1.5f && _body.linearVelocity.sqrMagnitude < 0.01f && _body.angularVelocity.sqrMagnitude < 0.04f)
            {
                _body.isKinematic = true;
            }
        }

        private void OnDisable()
        {
            GiveBackLight();
        }

        private void GiveBackLight()
        {
            if (_reserved)
            {
                FireLightBudget.Release(_shadows);
                _reserved = false;
            }

            if (_light != null)
            {
                _light.enabled = false;
                _light.intensity = 0f;
            }
        }

        private void UpdateSmoke(Vector3 wind)
        {
            if (_smokeRenderer == null)
            {
                return;
            }

            float afterBurn = Age - FlareModel.BurnSeconds;
            float fade = afterBurn > 0f ? 1f - afterBurn / SmokeFadeSeconds : 1f;
            if (fade <= 0f)
            {
                _smokeRenderer.enabled = false;
                return;
            }

            _smoke.position = _tip.position;
            // The column grows over the first seconds, as the first smoke climbs.
            float height = Mathf.Lerp(1.5f, 8f, Mathf.Clamp01(Age / 6f));
            _smokeBlock.SetVector(s_smoke, new Vector4(height, 0.12f, Mathf.Lerp(0.8f, 2.8f, Mathf.Clamp01(Age / 6f)), 0.55f * fade));
            _smokeBlock.SetVector(s_motion, new Vector4(8f, 0.45f, _seed * 13f, 1.2f));
            _smokeBlock.SetVector(s_wind, wind);
            Color glow = FlareModel.LightColor * (2.6f * (Burning ? Strength : 0f));
            glow.a = 1.4f;
            _smokeBlock.SetColor(s_glow, glow);
            _smokeRenderer.SetPropertyBlock(_smokeBlock);
        }

        private static ParticleSystem BuildSparks(Transform tip, Material material)
        {
            var host = new GameObject("Sparks");
            host.transform.SetParent(tip, false);
            // Out of the burning end, along the flare.
            host.transform.localRotation = Quaternion.LookRotation(Vector3.right * BurningEnd);
            var sparks = host.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = sparks.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.35f), new Color(1f, 0.85f, 0.7f));
            main.gravityModifier = 0.9f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.rateOverTime = 55f;

            ParticleSystem.ShapeModule shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.008f;

            ParticleSystem.ColorOverLifetimeModule colour = sparks.colorOverLifetime;
            colour.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.35f, 0.15f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;

            ParticleSystem.CollisionModule collision = sparks.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.bounce = 0.3f;
            collision.lifetimeLoss = 0.35f;
            collision.collidesWith = GameLayers.WorldMask;

            var renderer = host.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.035f;
            renderer.lengthScale = 1.2f;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return sparks;
        }

        // Two crossed tongues of flame for Labyrinth/Fire: every vertex at the centre of the flame,
        // TEXCOORD1 the corner offset in metres and a seed (see the shader).
        private static Mesh FlameMesh()
        {
            if (s_flameMesh != null)
            {
                return s_flameMesh;
            }

            const float width = 0.09f;
            const float height = 0.26f;
            var positions = new Vector3[8];
            var uvs = new Vector2[8];
            var corners = new Vector4[8];
            var indices = new int[12];
            for (int q = 0; q < 2; q++)
            {
                float w = width * (q == 0 ? 1f : 0.7f);
                float h = height * (q == 0 ? 1f : 0.8f);
                for (int c = 0; c < 4; c++)
                {
                    int v = q * 4 + c;
                    float u = c == 1 || c == 2 ? 1f : 0f;
                    float t = c >= 2 ? 1f : 0f;
                    positions[v] = Vector3.zero;
                    uvs[v] = new Vector2(u, t);
                    corners[v] = new Vector4((u - 0.5f) * w, t * h - 0.02f, 3.1f + q * 5.7f, 0f);
                }

                int i = q * 6;
                int b = q * 4;
                indices[i] = b;
                indices[i + 1] = b + 2;
                indices[i + 2] = b + 1;
                indices[i + 3] = b;
                indices[i + 4] = b + 3;
                indices[i + 5] = b + 2;
            }

            s_flameMesh = new Mesh { name = "FlareFlame", hideFlags = HideFlags.HideAndDontSave };
            s_flameMesh.SetVertices(positions);
            s_flameMesh.SetUVs(0, uvs);
            s_flameMesh.SetUVs(1, corners);
            s_flameMesh.SetTriangles(indices, 0);
            s_flameMesh.bounds = new Bounds(Vector3.up * 0.15f, Vector3.one * 0.6f);
            return s_flameMesh;
        }

        // One column of smoke puffs for Labyrinth/Smoke: positions at the origin, TEXCOORD0 the
        // corner, its place along the column and a random number, TEXCOORD1 two more.
        private static Mesh SmokeMesh()
        {
            if (s_smokeMesh != null)
            {
                return s_smokeMesh;
            }

            var positions = new Vector3[SmokePuffs * 4];
            var corners = new Vector4[SmokePuffs * 4];
            var randoms = new Vector2[SmokePuffs * 4];
            var indices = new int[SmokePuffs * 6];
            uint state = 0x9E3779B9u;
            for (int i = 0; i < SmokePuffs; i++)
            {
                float place = (i + 0.1f + 0.8f * Next(ref state)) / SmokePuffs;
                float own = Next(ref state);
                var extra = new Vector2(Next(ref state), Next(ref state));
                for (int c = 0; c < 4; c++)
                {
                    int v = i * 4 + c;
                    positions[v] = Vector3.zero;
                    corners[v] = new Vector4(c == 1 || c == 2 ? 1f : 0f, c >= 2 ? 1f : 0f, place, own);
                    randoms[v] = extra;
                }

                int k = i * 6;
                int b = i * 4;
                indices[k] = b;
                indices[k + 1] = b + 2;
                indices[k + 2] = b + 1;
                indices[k + 3] = b;
                indices[k + 4] = b + 3;
                indices[k + 5] = b + 2;
            }

            s_smokeMesh = new Mesh { name = "FlareSmoke", hideFlags = HideFlags.HideAndDontSave };
            s_smokeMesh.SetVertices(positions);
            s_smokeMesh.SetUVs(0, corners);
            s_smokeMesh.SetUVs(1, randoms);
            s_smokeMesh.SetTriangles(indices, 0);
            s_smokeMesh.bounds = new Bounds(Vector3.up * 5f, new Vector3(8f, 12f, 8f));
            return s_smokeMesh;
        }

        private static float Next(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state >> 8) * (1f / 16777216f);
        }
    }
}
