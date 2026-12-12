using System;
using UnityEngine;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>
    /// Health points of a living thing. They never come back on their own; only <see cref="Heal"/>
    /// (bandages, later) restores them, and nothing restores the dead.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1f)] private float _maxHealth = 100f;

        private float _current;
        private bool _initialized;

        /// <summary>Raised after every hit that took health away, including the lethal one.</summary>
        public event Action<DamageInfo> Damaged;

        /// <summary>Raised once, by the hit that took the last health point.</summary>
        public event Action<DamageInfo> Died;

        public static event Action<Health, DamageInfo> AnyDied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetListeners() => AnyDied = null;

        /// <summary>Raised whenever <see cref="Current"/> changes.</summary>
        public event Action<Health> Changed;

        public float Max => _maxHealth;

        public float Current
        {
            get
            {
                EnsureInitialized();
                return _current;
            }
        }

        public float Normalized => Current / _maxHealth;

        public bool IsDead { get; private set; }

        /// <summary>Sets the maximum and fills health up to it, bringing the dead back. Meant for setup.</summary>
        public void Initialize(float maxHealth)
        {
            _maxHealth = Mathf.Max(1f, maxHealth);
            _current = _maxHealth;
            IsDead = false;
            _initialized = true;
            Changed?.Invoke(this);
        }

        public void ApplyDamage(in DamageInfo damage)
        {
            EnsureInitialized();
            if (IsDead || damage.Amount <= 0f)
            {
                return;
            }

            _current = Mathf.Max(0f, _current - damage.Amount);
            Damaged?.Invoke(damage);
            Changed?.Invoke(this);

            if (_current <= 0f)
            {
                IsDead = true;
                Died?.Invoke(damage);
                AnyDied?.Invoke(this, damage);
            }
        }

        /// <summary>Restores up to <paramref name="amount"/> points, never above the maximum. Returns the points restored.</summary>
        public float Heal(float amount)
        {
            EnsureInitialized();
            if (IsDead || amount <= 0f)
            {
                return 0f;
            }

            float restored = Mathf.Min(amount, _maxHealth - _current);
            if (restored > 0f)
            {
                _current += restored;
                Changed?.Invoke(this);
            }

            return restored;
        }

        /// <summary>Sets the current points from a checkpoint. Does nothing once dead.</summary>
        public void Restore(float current)
        {
            EnsureInitialized();
            if (IsDead)
            {
                return;
            }

            _current = Mathf.Clamp(current, 1f, _maxHealth);
            Changed?.Invoke(this);
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (!_initialized)
            {
                Initialize(_maxHealth);
            }
        }
    }
}
