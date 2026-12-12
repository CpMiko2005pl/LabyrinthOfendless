using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>
    /// Ejected casings. Each one is built once, falls, ticks on the first bounce and is hidden after ten seconds.
    /// </summary>
    public sealed class ShellCasingPool : MonoBehaviour
    {
        public const int Capacity = 12;
        public const float Life = 10f;

        private readonly Slot[] _slots = new Slot[Capacity];
        private PhysicsMaterial _bouncy;
        private PhysicsMaterial _dead;
        private int _next;
        private bool _ready;

        public static ShellCasingPool Create(Transform parent)
        {
            var host = new GameObject("Shells");
            host.transform.SetParent(parent, false);
            var pool = host.AddComponent<ShellCasingPool>();
            pool.Build();
            return pool;
        }

        // Subscribed for the pool's whole life, not while enabled: the casings are scene-root bodies that
        // keep falling when the view model is switched off (the sketchbook does that), so they must
        // still follow a world shift.
        private void Awake()
        {
            WorldEvents.OriginShifted -= OnOriginShifted;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        private void OnDestroy()
        {
            WorldEvents.OriginShifted -= OnOriginShifted;
            Destroy(_bouncy);
            Destroy(_dead);
            for (int i = 0; i < Capacity; i++)
            {
                if (_slots[i] != null && _slots[i].Object != null)
                {
                    Destroy(_slots[i].Object);
                }
            }
        }

        public void Play(Transform muzzle)
        {
            if (!_ready)
            {
                return;
            }

            Slot slot = _slots[_next];
            _next = (_next + 1) % Capacity;
            slot.Age = 0f;
            slot.Bounced = false;
            slot.Live = true;
            slot.Collider.sharedMaterial = _bouncy;
            slot.Object.SetActive(true);
            slot.Body.position = muzzle.position + muzzle.right * 0.03f + muzzle.up * 0.01f;
            slot.Body.rotation = Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));
            slot.Body.linearVelocity = muzzle.right * 1.7f + muzzle.up * 1.3f + muzzle.forward * 0.35f;
            slot.Body.angularVelocity = new Vector3(Random.Range(-16f, 16f), Random.Range(-8f, 8f), Random.Range(-16f, 16f));
            slot.Body.WakeUp();
        }

        public void Tick(float deltaTime)
        {
            if (!_ready || deltaTime <= 0f)
            {
                return;
            }

            for (int i = 0; i < Capacity; i++)
            {
                Slot slot = _slots[i];
                if (!slot.Live)
                {
                    continue;
                }

                slot.Age += deltaTime;
                if (slot.Age >= Life)
                {
                    slot.Live = false;
                    slot.Object.SetActive(false);
                }
            }
        }

        private void OnOriginShifted(Vector3 offset)
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (_ready && _slots[i].Live && _slots[i].Body != null)
                {
                    _slots[i].Body.position += offset;
                }
            }
        }

        private void Build()
        {
            GameObject prefab = Resources.Load<GameObject>("Shell");
            AudioClip tick = Resources.Load<AudioClip>("shell_tick");
            if (prefab == null)
            {
                return;
            }

            _bouncy = new PhysicsMaterial("Shell bounce") { bounciness = 0.45f, dynamicFriction = 0.35f, staticFriction = 0.35f, bounceCombine = PhysicsMaterialCombine.Maximum };
            _dead = new PhysicsMaterial("Shell rest") { bounciness = 0f, dynamicFriction = 0.8f, staticFriction = 0.8f };
            Collider[] player = PlayerCharacter.Instance != null
                ? PlayerCharacter.Instance.GetComponentsInChildren<Collider>()
                : null;

            for (int i = 0; i < Capacity; i++)
            {
                GameObject casing = Instantiate(prefab);
                casing.name = "Shell";
                var body = casing.AddComponent<Rigidbody>();
                body.mass = 0.02f;
                body.collisionDetectionMode = CollisionDetectionMode.Continuous;
                body.interpolation = RigidbodyInterpolation.None;
                var collider = casing.AddComponent<CapsuleCollider>();
                collider.radius = 0.005f;
                collider.height = 0.02f;
                collider.direction = 1;
                collider.sharedMaterial = _bouncy;
                var audio = casing.AddComponent<AudioSource>();
                audio.spatialBlend = 1f;
                audio.playOnAwake = false;
                audio.maxDistance = 8f;
                audio.minDistance = 0.4f;
                var behaviour = casing.AddComponent<ShellCasing>();
                var slot = new Slot
                {
                    Object = casing,
                    Body = body,
                    Collider = collider,
                    Audio = audio,
                    Tick = tick,
                    Dead = _dead,
                };
                behaviour.Bind(slot);
                if (player != null)
                {
                    for (int c = 0; c < player.Length; c++)
                    {
                        if (player[c] != null)
                        {
                            Physics.IgnoreCollision(collider, player[c]);
                        }
                    }
                }

                casing.SetActive(false);
                _slots[i] = slot;
            }

            _ready = true;
        }

        public sealed class Slot
        {
            public GameObject Object;
            public Rigidbody Body;
            public Collider Collider;
            public AudioSource Audio;
            public AudioClip Tick;
            public PhysicsMaterial Dead;
            public float Age;
            public bool Live;
            public bool Bounced;
        }
    }
}
