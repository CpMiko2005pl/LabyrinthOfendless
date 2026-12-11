using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// Sprint stamina from 0 to 1. Sprinting drains it; after a short rest it refills. Once it
    /// runs out, sprinting stays locked until it has refilled to the resume threshold.
    /// </summary>
    public sealed class Stamina
    {
        private readonly float _sprintDuration;
        private readonly float _recoveryDuration;
        private readonly float _recoveryDelay;
        private readonly float _resumeThreshold;
        private float _timeSinceUse;

        public Stamina(float sprintDuration, float recoveryDuration, float recoveryDelay, float resumeThreshold)
        {
            _sprintDuration = Mathf.Max(0.01f, sprintDuration);
            _recoveryDuration = Mathf.Max(0.01f, recoveryDuration);
            _recoveryDelay = Mathf.Max(0f, recoveryDelay);
            _resumeThreshold = Mathf.Clamp01(resumeThreshold);
            _timeSinceUse = _recoveryDelay;
        }

        /// <summary>1 is full, 0 is empty.</summary>
        public float Normalized { get; private set; } = 1f;

        /// <summary>True from the moment stamina runs out until it refills to the resume threshold.</summary>
        public bool IsExhausted { get; private set; }

        public bool CanSprint => !IsExhausted && Normalized > 0f;

        /// <summary>Advances time. Asking to sprint when <see cref="CanSprint"/> is false counts as resting.</summary>
        public void Tick(float deltaTime, bool sprinting)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (sprinting && CanSprint)
            {
                _timeSinceUse = 0f;
                Normalized = Mathf.Max(0f, Normalized - deltaTime / _sprintDuration);
                if (Normalized <= 0f)
                {
                    IsExhausted = true;
                }

                return;
            }

            _timeSinceUse += deltaTime;
            if (_timeSinceUse > _recoveryDelay)
            {
                Normalized = Mathf.Min(1f, Normalized + deltaTime / _recoveryDuration);
            }

            if (IsExhausted && Normalized >= _resumeThreshold)
            {
                IsExhausted = false;
            }
        }
    }
}
