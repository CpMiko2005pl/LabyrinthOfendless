using LabyrinthOfEndless.Combat;
using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// What follows when the player's health runs out: control stops, the view drops to the
    /// ground and the HUD waits for a new run.
    /// <see cref="PlayerCharacter"/> calls <see cref="Tick"/> once the player is dead.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerDeath : MonoBehaviour
    {
        private const float GroundEyeHeight = 0.25f;
        private const float FallRollDegrees = 75f;

        private Health _health;
        private PlayerHealthSettings _settings;
        private Transform _cameraPivot;
        private Vector3 _pivotFrom;
        private Quaternion _pivotFromRotation;
        private float _sinceDeath;

        public bool IsDead { get; private set; }

        /// <summary>The hit that killed the player. Meaningful only once <see cref="IsDead"/> is true.</summary>
        public DamageInfo CauseOfDeath { get; private set; }

        /// <summary>Seconds since death, 0 while alive.</summary>
        public float SecondsSinceDeath => IsDead ? _sinceDeath : 0f;

        public void Initialize(Health health, PlayerHealthSettings settings, Transform cameraPivot)
        {
            _health = health;
            _settings = settings;
            _cameraPivot = cameraPivot;
            _health.Died += OnDied;
        }

        public void Tick(float deltaTime)
        {
            if (!IsDead)
            {
                return;
            }

            _sinceDeath += deltaTime;

            // Ease in: the view falls faster as it goes.
            float t = Mathf.Clamp01(_sinceDeath / _settings.DeathCameraDropTime);
            float fall = t * t;
            _cameraPivot.localPosition = Vector3.Lerp(_pivotFrom, new Vector3(0f, GroundEyeHeight, 0f), fall);
            _cameraPivot.localRotation = _pivotFromRotation * Quaternion.Euler(0f, 0f, FallRollDegrees * fall);
        }

        private void OnDied(DamageInfo damage)
        {
            IsDead = true;
            CauseOfDeath = damage;
            _sinceDeath = 0f;
            _pivotFrom = _cameraPivot.localPosition;
            _pivotFromRotation = _cameraPivot.localRotation;
            Debug.Log($"[Player] Died ({damage.Kind}).");
        }

        private void OnDestroy()
        {
            if (_health != null)
            {
                _health.Died -= OnDied;
            }
        }
    }
}
