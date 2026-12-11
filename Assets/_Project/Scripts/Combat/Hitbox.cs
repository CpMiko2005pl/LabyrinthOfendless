using UnityEngine;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>
    /// A collider that stands for part of a body, such as the head. It passes hits on to the
    /// owner's <see cref="Health"/>, multiplied and marked with its <see cref="BodyPart"/>.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [DisallowMultipleComponent]
    public sealed class Hitbox : MonoBehaviour, IDamageable
    {
        [SerializeField] private Health _health;
        [SerializeField] private BodyPart _bodyPart = BodyPart.Body;
        [SerializeField, Min(0f)] private float _multiplier = 1f;

        public Health Health => _health;

        public BodyPart BodyPart => _bodyPart;

        public float Multiplier => _multiplier;

        public bool IsDead => _health == null || _health.IsDead;

        public void Initialize(Health health, BodyPart bodyPart, float multiplier)
        {
            _health = health;
            _bodyPart = bodyPart;
            _multiplier = Mathf.Max(0f, multiplier);
        }

        public void ApplyDamage(in DamageInfo damage)
        {
            if (_health != null)
            {
                _health.ApplyDamage(damage.Scaled(_multiplier, _bodyPart));
            }
        }
    }
}
