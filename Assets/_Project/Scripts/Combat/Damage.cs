using UnityEngine;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>Helpers for anything that deals damage: bullets, blows, traps.</summary>
    public static class Damage
    {
        /// <summary>
        /// What takes damage when <paramref name="collider"/> is hit: a damageable on the collider
        /// itself (usually a <see cref="Hitbox"/>), otherwise the nearest one on its parents. Null if none.
        /// </summary>
        public static IDamageable FindTarget(Collider collider)
        {
            if (collider == null)
            {
                return null;
            }

            if (collider.TryGetComponent(out IDamageable direct))
            {
                return direct;
            }

            return collider.GetComponentInParent<IDamageable>();
        }

        /// <summary>Applies <paramref name="damage"/> to whatever <paramref name="collider"/> belongs to. False if nothing living was hit.</summary>
        public static bool TryApply(Collider collider, in DamageInfo damage)
        {
            IDamageable target = FindTarget(collider);
            if (target == null || target.IsDead)
            {
                return false;
            }

            target.ApplyDamage(damage);
            return true;
        }
    }
}
