using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// The player's health, fall damage and what follows death. The player loads the asset named
    /// <see cref="ResourceName"/> from a Resources folder; while there is none, the defaults below are used.
    /// </summary>
    [CreateAssetMenu(fileName = ResourceName, menuName = "Labyrinth/Player Health Settings")]
    public sealed class PlayerHealthSettings : ScriptableObject
    {
        /// <summary>Name to give the asset, and the name the player passes to Resources.Load.</summary>
        public const string ResourceName = "PlayerHealthSettings";

        [SerializeField, Min(1f)] private float _maxHealth = 100f;

        [Header("Falls (landing speed, m/s)")]
        [SerializeField, Min(0f)] private float _safeFallSpeed = 11f;
        [SerializeField, Min(0f)] private float _lethalFallSpeed = 20f;

        [Header("Death (s)")]
        [SerializeField, Min(0.1f)] private float _deathCameraDropTime = 0.8f;
        [SerializeField, Min(0.5f)] private float _restartDelay = 4f;

        public float MaxHealth => _maxHealth;

        /// <summary>Highest landing speed that does no harm; with the default gravity, a drop of about 3 m.</summary>
        public float SafeFallSpeed => _safeFallSpeed;

        /// <summary>Landing speed that takes all health; with the default gravity, a drop of about 10 m.</summary>
        public float LethalFallSpeed => _lethalFallSpeed;

        /// <summary>How long the view takes to drop to the ground after death.</summary>
        public float DeathCameraDropTime => _deathCameraDropTime;

        /// <summary>Seconds from death until the labyrinth starts again.</summary>
        public float RestartDelay => _restartDelay;

        /// <summary>Damage for landing at <paramref name="fallSpeed"/>: none up to the safe speed, rising evenly to all health at the lethal speed.</summary>
        public float FallDamageFor(float fallSpeed)
        {
            if (fallSpeed <= _safeFallSpeed)
            {
                return 0f;
            }

            float range = Mathf.Max(0.01f, _lethalFallSpeed - _safeFallSpeed);
            return (fallSpeed - _safeFallSpeed) / range * _maxHealth;
        }
    }
}
