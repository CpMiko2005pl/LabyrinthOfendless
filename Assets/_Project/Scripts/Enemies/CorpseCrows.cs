using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// A few ravens circling high over a fresh body, above the walls, so the player sees from
    /// far off that someone died there (DESIGN 14.1). They fly in from afar, circle and caw, and
    /// fly off again when told. The circle is worked out from the body every frame, so the
    /// flock goes with the origin like the body does.
    /// </summary>
    public sealed class CorpseCrows : MonoBehaviour
    {
        /// <summary>Birds circle this high above the body, metres (walls are 7-12 m).</summary>
        public const float MinHeight = 16f;
        public const float MaxHeight = 24f;

        private const float MinRadius = 4f;
        private const float MaxRadius = 9f;
        private const float MinSpeed = 6.5f;
        private const float MaxSpeed = 8.5f;
        private const float ArriveSeconds = 9f;
        private const float ArriveDistance = 70f;
        private const float ArriveHeight = 38f;
        private const float BankDegrees = 24f;
        private const float MinCawGap = 3f;
        private const float MaxCawGap = 11f;

        private sealed class Bird
        {
            public Transform Body;
            public float Radius;
            public float Height;
            public float AngularSpeed;
            public float Angle;
            public float Bob;
            public Vector3 Entry;
            public Vector3 LastPosition;
        }

        private Transform _centre;
        private Bird[] _birds;
        private CorpseResources _resources;
        private AudioSource _voice;
        private System.Random _random;
        private float _age;
        private float _leaving = -1f;
        private float _nextCaw;

        /// <summary>Whether the flock has been told to go.</summary>
        public bool Leaving => _leaving >= 0f;

        /// <summary>Sends a flock to circle over <paramref name="centre"/>; null when the raven model is not built.</summary>
        public static CorpseCrows Create(Transform centre, int seed)
        {
            CorpseResources resources = CorpseResources.Load();
            if (resources == null || resources.Raven == null || centre == null)
            {
                return null;
            }

            var host = new GameObject("Crows");
            var crows = host.AddComponent<CorpseCrows>();
            crows.Build(centre, resources, seed);
            return crows;
        }

        /// <summary>The birds fly off and the flock is gone a few seconds later.</summary>
        public void Leave()
        {
            if (_leaving < 0f)
            {
                _leaving = 0f;
            }
        }

        private void Build(Transform centre, CorpseResources resources, int seed)
        {
            _centre = centre;
            _resources = resources;
            _random = new System.Random(seed);
            transform.position = centre.position + Vector3.up * MinHeight;

            int count = 3 + _random.Next(3);
            _birds = new Bird[count];
            float direction = _random.Next(2) == 0 ? 1f : -1f;
            float from = Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < count; i++)
            {
                var pivot = new GameObject("Raven").transform;
                pivot.SetParent(transform, false);
                GameObject model = Instantiate(resources.Raven, pivot, false);
                model.transform.localRotation = Quaternion.Euler(0f, resources.ModelYaw, 0f);
                Dress(model, resources.RavenMaterial);

                float radius = Range(MinRadius, MaxRadius);
                float approach = from + Range(-0.5f, 0.5f);
                var bird = new Bird
                {
                    Body = pivot,
                    Radius = radius,
                    Height = Range(MinHeight, MaxHeight),
                    AngularSpeed = direction * Range(MinSpeed, MaxSpeed) / radius,
                    Angle = Range(0f, Mathf.PI * 2f),
                    Bob = Range(0f, 10f),
                    Entry = new Vector3(Mathf.Cos(approach), 0f, Mathf.Sin(approach)) * ArriveDistance * Range(0.85f, 1.15f)
                        + Vector3.up * ArriveHeight * Range(0.85f, 1.1f),
                };
                bird.LastPosition = centre.position + bird.Entry;
                pivot.position = bird.LastPosition;
                _birds[i] = bird;
            }

            _voice = gameObject.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.spatialBlend = 1f;
            _voice.rolloffMode = AudioRolloffMode.Linear;
            _voice.minDistance = 6f;
            _voice.maxDistance = 95f;
            _voice.dopplerLevel = 0f;
            _nextCaw = ArriveSeconds * 0.6f;
        }

        private void Dress(GameObject model, Material material)
        {
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                if (material != null)
                {
                    renderer.sharedMaterial = material;
                }

                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    // High in the sky the wings flap past the bind-pose bounds.
                    skinned.updateWhenOffscreen = false;
                    skinned.localBounds = new Bounds(Vector3.zero, Vector3.one * 3f);
                }
            }

            var animation = model.GetComponentInChildren<Animation>(true);
            if (animation != null)
            {
                foreach (AnimationState state in animation)
                {
                    state.wrapMode = WrapMode.Loop;
                    state.speed = Range(0.85f, 1.15f);
                    state.normalizedTime = Range(0f, 1f);
                    animation.Play(state.name);
                    break;
                }
            }
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (_centre == null)
            {
                Leave();
            }

            if (deltaTime <= 0f)
            {
                return;
            }

            _age += deltaTime;
            if (_leaving >= 0f)
            {
                _leaving += deltaTime;
                if (_leaving >= ArriveSeconds)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            Vector3 centre = _centre != null ? _centre.position : transform.position - Vector3.up * MinHeight;
            transform.position = centre + Vector3.up * MinHeight;
            float settle = _leaving >= 0f
                ? 1f - Mathf.SmoothStep(0f, 1f, _leaving / ArriveSeconds)
                : Mathf.SmoothStep(0f, 1f, _age / ArriveSeconds);

            for (int i = 0; i < _birds.Length; i++)
            {
                Bird bird = _birds[i];
                bird.Angle += bird.AngularSpeed * deltaTime;
                float bob = Mathf.Sin((_age + bird.Bob) * 0.7f) * 1.2f;
                var circle = new Vector3(Mathf.Cos(bird.Angle) * bird.Radius, bird.Height + bob, Mathf.Sin(bird.Angle) * bird.Radius);
                Vector3 position = centre + Vector3.Lerp(bird.Entry, circle, settle);

                // Faces where it flies; leans into the turn while it circles.
                Vector3 velocity = position - bird.LastPosition;
                bird.LastPosition = position;
                if (velocity.sqrMagnitude > 1e-6f && velocity.sqrMagnitude < 25f)
                {
                    float bank = -Mathf.Sign(bird.AngularSpeed) * BankDegrees * settle;
                    Quaternion facing = Quaternion.LookRotation(velocity.normalized) * Quaternion.Euler(0f, 0f, bank);
                    bird.Body.rotation = Quaternion.Slerp(bird.Body.rotation, facing, 1f - Mathf.Exp(-6f * deltaTime));
                }

                bird.Body.position = position;
            }

            Caw(deltaTime);
        }

        private void Caw(float deltaTime)
        {
            _nextCaw -= deltaTime;
            if (_nextCaw > 0f || _leaving >= 0f)
            {
                return;
            }

            _nextCaw = Range(MinCawGap, MaxCawGap);
            AudioClip[] caws = _resources.Caws;
            AudioClip clip = _age < ArriveSeconds && _resources.Flock != null
                ? _resources.Flock
                : caws.Length > 0 ? caws[_random.Next(caws.Length)] : null;
            if (clip == null)
            {
                return;
            }

            _voice.pitch = Range(0.9f, 1.1f);
            _voice.PlayOneShot(clip, Range(0.6f, 0.9f));
        }

        private float Range(float min, float max)
        {
            return min + (float)_random.NextDouble() * (max - min);
        }
    }
}
