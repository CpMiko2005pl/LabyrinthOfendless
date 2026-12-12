using UnityEngine;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>
    /// An open wound and when it lets a drop fall (DESIGN.md 4.3). A blow or a bullet opens it
    /// or makes it worse; it closes on its own only slowly, and at once when it is dressed. The
    /// worse the wound, the closer the drops: one every few metres walked, and now and then one
    /// where the wounded stands still. Plain C#.
    /// </summary>
    public sealed class BloodWound
    {
        /// <summary>Seconds a wound at its worst takes to close by itself.</summary>
        public const float ClotTime = 360f;

        /// <summary>Metres walked between drops for a light wound and for the worst one.</summary>
        public const float LightSpacing = 3.6f;
        public const float HeavySpacing = 1.1f;

        /// <summary>Seconds between drops standing still, light wound and worst one.</summary>
        public const float LightStandingInterval = 9f;
        public const float HeavyStandingInterval = 3f;

        /// <summary>Damage that opens a wound at its worst in one go.</summary>
        public const float HeavyDamage = 45f;

        // Slower than this, m/s, counts as standing still.
        private const float StillSpeed = 0.3f;

        private float _walked;
        private float _stood;

        /// <summary>How badly it bleeds, 0 closed to 1.</summary>
        public float Severity { get; private set; }

        public bool IsBleeding => Severity > 0f;

        /// <summary>Metres between drops at the current severity.</summary>
        public float Spacing => Mathf.Lerp(LightSpacing, HeavySpacing, Severity);

        /// <summary>A hit: blows and bullets cut, falls and the like do not.</summary>
        public void Hurt(float damage, DamageKind kind)
        {
            if (damage <= 0f || (kind != DamageKind.Bullet && kind != DamageKind.Melee))
            {
                return;
            }

            bool fresh = Severity <= 0f;
            Severity = Mathf.Clamp01(Mathf.Max(Severity, 0.25f) + damage / HeavyDamage * 0.75f);
            if (fresh)
            {
                // The first drop falls at once, where the blow landed.
                _walked = LightSpacing;
            }
        }

        /// <summary>Dressed with a bandage or tended at rest: the bleeding stops.</summary>
        public void Dress()
        {
            Severity = 0f;
            _walked = 0f;
            _stood = 0f;
        }

        /// <summary>
        /// Advances the wound by <paramref name="deltaTime"/> while the wounded covers
        /// <paramref name="moved"/> metres. True when a drop falls now.
        /// </summary>
        public bool Tick(float deltaTime, float moved)
        {
            if (Severity <= 0f)
            {
                return false;
            }

            Severity = Mathf.Max(0f, Severity - deltaTime / ClotTime);
            if (Severity <= 0f)
            {
                Dress();
                return false;
            }

            _walked += moved;
            _stood = moved > StillSpeed * deltaTime ? 0f : _stood + deltaTime;
            if (_walked >= Spacing)
            {
                _walked = 0f;
                _stood = 0f;
                return true;
            }

            if (_stood >= Mathf.Lerp(LightStandingInterval, HeavyStandingInterval, Severity))
            {
                _stood = 0f;
                return true;
            }

            return false;
        }
    }
}
