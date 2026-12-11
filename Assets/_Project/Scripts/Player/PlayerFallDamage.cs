using LabyrinthOfEndless.Combat;
using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>Hurts the player on hard landings, as <see cref="PlayerHealthSettings.FallDamageFor"/> says.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerFallDamage : MonoBehaviour
    {
        private FirstPersonMotor _motor;
        private Health _health;
        private PlayerHealthSettings _settings;

        public void Initialize(FirstPersonMotor motor, Health health, PlayerHealthSettings settings)
        {
            _motor = motor;
            _health = health;
            _settings = settings;
            _motor.Landed += OnLanded;
        }

        private void OnLanded(float fallSpeed)
        {
            float amount = _settings.FallDamageFor(fallSpeed);
            if (amount > 0f)
            {
                _health.ApplyDamage(new DamageInfo(amount, DamageKind.Fall, transform.position, Vector3.down, null));
            }
        }

        private void OnDestroy()
        {
            if (_motor != null)
            {
                _motor.Landed -= OnLanded;
            }
        }
    }
}
