using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    /// <summary>
    /// A stone in flight. Where it strikes it is heard (<see cref="Noise"/>), so enemies go to look
    /// there; it clatters on, more quietly, and once it lies still it can be picked up again.
    /// Pooled by <see cref="PlayerThrowing"/>.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ThrownStone : MonoBehaviour
    {
        /// <summary>Raised for every collision while the stone is flying: contact point, surface and impact speed.</summary>
        public static event System.Action<Vector3, Collider, float> Impacted;

        private const float Radius = 0.045f;
        private const float RestSpeed = 0.12f;
        private const float RestSeconds = 0.6f;
        private const float SoundGap = 0.06f;

        private static PhysicsMaterial s_stone;

        private Rigidbody _body;
        private SphereCollider _collider;
        private AudioSource _audio;
        private Pickup _pickup;
        private BoxCollider _trigger;
        private ItemResources _resources;
        private float _still;
        private float _lastSound;
        private bool _heard;
        private uint _roll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAudioEvents() => Impacted = null;

        /// <summary>True from the throw until the stone lies still.</summary>
        public bool Flying { get; private set; }

        /// <summary>Strikes heard by enemies so far, for tests and the log.</summary>
        public int NoisesMade { get; private set; }

        /// <summary>Builds a pooled stone under <paramref name="parent"/>; it starts hidden.</summary>
        public static ThrownStone Create(Transform parent, ItemResources resources, uint seed)
        {
            Pickup pickup = Pickup.Create(parent, SupplyKind.Stone);
            pickup.name = "ThrownStone";
            pickup.Loose = true;
            GameObject root = pickup.gameObject;

            var stone = root.AddComponent<ThrownStone>();
            stone._pickup = pickup;
            stone._trigger = root.GetComponent<BoxCollider>();
            stone._resources = resources;
            stone._roll = seed | 1u;

            // The solid body sits on a child on the default layer, so it hits the world like
            // anything else while the pickup trigger keeps its own layer.
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = Vector3.up * Radius;
            stone._collider = body.AddComponent<SphereCollider>();
            stone._collider.radius = Radius;
            if (s_stone == null)
            {
                s_stone = new PhysicsMaterial("ThrownStone")
                {
                    bounciness = 0.22f,
                    dynamicFriction = 0.55f,
                    staticFriction = 0.7f,
                    bounceCombine = PhysicsMaterialCombine.Average,
                };
            }

            stone._collider.sharedMaterial = s_stone;

            stone._body = root.GetComponent<Rigidbody>();
            stone._body.mass = 0.35f;
            stone._body.linearDamping = 0.02f;
            stone._body.angularDamping = 0.4f;
            stone._body.interpolation = RigidbodyInterpolation.Interpolate;
            stone._body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            stone._audio = root.AddComponent<AudioSource>();
            stone._audio.playOnAwake = false;
            stone._audio.spatialBlend = 1f;
            stone._audio.rolloffMode = AudioRolloffMode.Logarithmic;
            stone._audio.minDistance = 1.5f;
            stone._audio.maxDistance = 40f;
            stone._audio.dopplerLevel = 0f;

            root.SetActive(false);
            return stone;
        }

        /// <summary>Lets the stone fly from <paramref name="position"/> at <paramref name="velocity"/>.</summary>
        public void Launch(Vector3 position, Vector3 velocity, Collider thrower)
        {
            gameObject.SetActive(true);
            _body.isKinematic = false;
            _body.position = position;
            transform.position = position;
            _body.rotation = UnityEngine.Random.rotationUniform;
            _body.linearVelocity = velocity;
            _body.angularVelocity = UnityEngine.Random.insideUnitSphere * 18f;
            if (thrower != null)
            {
                Physics.IgnoreCollision(_collider, thrower, true);
            }

            _trigger.enabled = false;
            Flying = true;
            _still = 0f;
            _heard = false;
            NoisesMade = 0;
        }

        /// <summary>Hides the stone and returns it to the pool.</summary>
        public void Stow()
        {
            Flying = false;
            if (!_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }

            gameObject.SetActive(false);
        }

        /// <summary>Moves the stone with the world when the origin shifts.</summary>
        public void Shift(Vector3 offset)
        {
            transform.position += offset;
            _body.position += offset;
        }

        private void FixedUpdate()
        {
            if (!Flying)
            {
                return;
            }

            _still = _body.linearVelocity.magnitude < RestSpeed ? _still + Time.fixedDeltaTime : 0f;
            if (_still < RestSeconds)
            {
                return;
            }

            // At rest: no more physics, and it can be picked up again.
            Flying = false;
            _body.isKinematic = true;
            // Upright on the spot where the ball lies, so the mesh sits on the ground and the
            // pickup trigger is level.
            Vector3 centre = _collider.transform.position;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            transform.position = centre - Vector3.up * Radius;
            _trigger.enabled = true;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!Flying)
            {
                return;
            }

            float speed = collision.relativeVelocity.magnitude;
            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            float volume = ThrowModel.ImpactVolume(speed);
            if (volume > 0.02f && Time.time - _lastSound > SoundGap)
            {
                _lastSound = Time.time;
                if (Impacted != null)
                {
                    Impacted.Invoke(point, collision.collider, speed);
                }
                else
                {
                    AudioClip clip = ItemResources.Pick(_resources.StoneImpacts, NextRoll());
                    if (clip != null)
                    {
                        _audio.pitch = 0.92f + 0.16f * NextRoll();
                        _audio.PlayOneShot(clip, volume);
                    }
                }
            }

            // The first strike is the loud one; bounces are heard only if they are hard.
            float radius = ThrowModel.ImpactNoiseRadius(speed);
            if (radius > 0f && (!_heard || radius > ThrowModel.LoudestStone * 0.45f))
            {
                _heard = true;
                NoisesMade++;
                Noise.Emit(point, radius, gameObject);
            }
        }

        private float NextRoll()
        {
            _roll ^= _roll << 13;
            _roll ^= _roll >> 17;
            _roll ^= _roll << 5;
            return (_roll >> 8) * (1f / 16777216f);
        }
    }
}
