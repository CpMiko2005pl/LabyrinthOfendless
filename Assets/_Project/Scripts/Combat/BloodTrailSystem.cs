using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>
    /// Lets the wounded player bleed onto the ground (DESIGN.md 4.3). Blows and bullets open the
    /// wound, any healing (a bandage, rest in a hideout) dresses it, deep water breaks the trail
    /// and rain washes the drops away sooner. The hunters read <see cref="Trail"/>. One per
    /// labyrinth scene; no allocations per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BloodTrailSystem : MonoBehaviour
    {
        // A drop lies this far above the ground along its normal, so it does not flicker with it.
        private const float Lift = 0.02f;
        private const float RayStart = 0.4f;
        private const float RayLength = 1.1f;

        // A step longer than this in one frame is a teleport (placement, origin shift), not a walk.
        private const float TeleportDistance = 4f;

        private const float SmallDrop = 0.24f;
        private const float LargeDrop = 0.5f;

        private static BloodTrailSystem s_instance;

        /// <summary>Raised when a wound opens, worsens, or closes: active state and severity.</summary>
        public static event System.Action<bool, float> WoundChanged;

        private readonly BloodTrail _trail = new BloodTrail();
        private BloodBleeding _bleeding;
        private BloodTrailView _view;
        private Health _health;
        private Transform _body;
        private Vector3 _lastFeet;
        private float _lastHealth;
        private System.Random _random;

        /// <summary>The trail of the player in this scene, or null outside a labyrinth.</summary>
        public static BloodTrail Trail => s_instance != null ? s_instance._trail : null;

        /// <summary>The player's wound, or null outside a labyrinth.</summary>
        public static BloodWound Wound => s_instance != null ? s_instance._bleeding.Wound : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            WoundChanged = null;
        }

        /// <summary>Starts bleeding for <paramref name="health"/>, laying drops at <paramref name="body"/>'s feet.</summary>
        public static BloodTrailSystem Attach(Health health, Transform body)
        {
            if (s_instance != null)
            {
                Destroy(s_instance.gameObject);
            }

            var system = new GameObject("BloodTrail").AddComponent<BloodTrailSystem>();
            system.Bind(health, body);
            return system;
        }

        private void Bind(Health health, Transform body)
        {
            s_instance = this;
            _health = health;
            _body = body;
            _lastFeet = body.position;
            _lastHealth = health.Current;
            _random = new System.Random(health.GetInstanceID());
            _bleeding = new BloodBleeding(_trail);
            _view = gameObject.AddComponent<BloodTrailView>();
            _view.Show(_trail);

            _health.Damaged += OnDamaged;
            _health.Changed += OnHealthChanged;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        private void OnDestroy()
        {
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Changed -= OnHealthChanged;
            }

            WorldEvents.OriginShifted -= OnOriginShifted;
            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void OnDamaged(DamageInfo damage)
        {
            float previousSeverity = _bleeding.Wound.Severity;
            _bleeding.Wound.Hurt(damage.Amount, damage.Kind);
            if (!Mathf.Approximately(previousSeverity, _bleeding.Wound.Severity))
            {
                WoundChanged?.Invoke(_bleeding.Wound.IsBleeding, _bleeding.Wound.Severity);
            }
        }

        private void OnHealthChanged(Health health)
        {
            // Health comes back only from a bandage or rest; either way the wound is dressed.
            if (health.Current > _lastHealth)
            {
                bool wasBleeding = _bleeding.Wound.IsBleeding;
                _bleeding.Dress();
                if (wasBleeding)
                {
                    WoundChanged?.Invoke(false, 0f);
                }
            }

            _lastHealth = health.Current;
        }

        private void OnOriginShifted(Vector3 offset)
        {
            _trail.Shift(offset);
            _lastFeet += offset;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            _trail.Tick(deltaTime, Atmosphere.Rain);
            if (_body == null || _health == null || _health.IsDead || deltaTime <= 0f)
            {
                return;
            }

            Vector3 feet = _body.position;
            Vector3 step = feet - _lastFeet;
            _lastFeet = feet;
            step.y = 0f;
            float moved = step.magnitude;
            if (moved > TeleportDistance)
            {
                moved = 0f;
            }

            bool wasBleeding = _bleeding.Wound.IsBleeding;
            if (_bleeding.Tick(deltaTime, moved, WorldWater.DepthAt(feet)))
            {
                LayDrop(feet);
            }
            if (wasBleeding && !_bleeding.Wound.IsBleeding)
            {
                WoundChanged?.Invoke(false, 0f);
            }
        }

        private void LayDrop(Vector3 feet)
        {
            const int mask = GameLayers.GroundMask | (1 << GameLayers.Prop);
            if (!Physics.Raycast(feet + Vector3.up * RayStart, Vector3.down, out RaycastHit hit, RayLength, mask,
                    QueryTriggerInteraction.Ignore))
            {
                return;
            }

            float severity = _bleeding.Wound.Severity;
            float size = Mathf.Lerp(SmallDrop, LargeDrop, severity) * (0.8f + 0.4f * (float)_random.NextDouble());

            // Drops land a little to either side of the feet, not on one line.
            Vector3 side = new Vector3((float)_random.NextDouble() - 0.5f, 0f, (float)_random.NextDouble() - 0.5f) * 0.35f;
            Vector3 point = hit.point + Vector3.ProjectOnPlane(side, hit.normal) + hit.normal * Lift;
            _trail.Add(point, hit.normal, size, _random.Next(BloodTrailView.Looks));
        }
    }
}
