using System;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// One close-range blow: the animator state that shows it, how long it lasts and the moment
    /// the fist lands. The asset builder measures the timing from the clip.
    /// </summary>
    [Serializable]
    public sealed class EnemyAttackMove
    {
        [SerializeField] private string _state = "Attack";
        [SerializeField, Min(0.05f)] private float _duration = 0.9f;
        [SerializeField, Min(0f)] private float _strikeTime = 0.3f;
        [SerializeField, Min(0f)] private float _minDamage = 14f;
        [SerializeField, Min(0f)] private float _maxDamage = 20f;

        public EnemyAttackMove()
        {
        }

        public EnemyAttackMove(string state, float duration, float strikeTime, float minDamage, float maxDamage)
        {
            _state = state;
            _duration = Mathf.Max(0.05f, duration);
            _strikeTime = Mathf.Clamp(strikeTime, 0f, _duration);
            _minDamage = Mathf.Max(0f, minDamage);
            _maxDamage = Mathf.Max(_minDamage, maxDamage);
        }

        /// <summary>Animator state on the base layer.</summary>
        public string State => _state;

        /// <summary>Seconds from the start of the blow until the enemy may move again.</summary>
        public float Duration => _duration;

        /// <summary>Seconds from the start of the blow until it hits, if the target is still in reach.</summary>
        public float StrikeTime => Mathf.Min(_strikeTime, _duration);

        public float MinDamage => _minDamage;
        public float MaxDamage => Mathf.Max(_minDamage, _maxDamage);
    }
}
