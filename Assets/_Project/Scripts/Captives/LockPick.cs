namespace LabyrinthOfEndless.Captives
{
    /// <summary>What one step of breaking a padlock brought.</summary>
    public struct LockPickStep
    {
        /// <summary>The player has just set to work on the lock.</summary>
        public bool Started;

        /// <summary>The work stopped before the lock gave (E let go, or the player walked off); it starts again from nothing.</summary>
        public bool Stopped;

        /// <summary>The lock gave this step.</summary>
        public bool Opened;

        /// <summary>The iron grinds loud enough to be heard (on starting, then every <see cref="LockPick.NoiseInterval"/>).</summary>
        public bool Noise;
    }

    /// <summary>
    /// Wrenching a padlock off its hasp: E held for <see cref="Seconds"/> while within reach.
    /// Letting go or walking away loses the work. Pure state, stepped by <c>CaptiveField</c>.
    /// </summary>
    public sealed class LockPick
    {
        public const float Seconds = 4f;
        public const float NoiseInterval = 1.25f;

        private float _sinceNoise;

        /// <summary>0 to 1 while working at it.</summary>
        public float Progress { get; private set; }

        public bool IsWorking { get; private set; }

        public bool IsOpen { get; private set; }

        public LockPickStep Step(bool holding, bool inReach, float seconds)
        {
            var step = new LockPickStep();
            if (IsOpen)
            {
                return step;
            }

            if (!holding || !inReach)
            {
                if (IsWorking)
                {
                    IsWorking = false;
                    Progress = 0f;
                    step.Stopped = true;
                }

                return step;
            }

            if (!IsWorking)
            {
                IsWorking = true;
                Progress = 0f;
                _sinceNoise = 0f;
                step.Started = true;
                step.Noise = true;
            }
            else
            {
                _sinceNoise += seconds;
                if (_sinceNoise >= NoiseInterval)
                {
                    _sinceNoise -= NoiseInterval;
                    step.Noise = true;
                }
            }

            Progress = UnityEngine.Mathf.Min(1f, Progress + seconds / Seconds);
            if (Progress >= 1f)
            {
                IsOpen = true;
                IsWorking = false;
                step.Opened = true;
            }

            return step;
        }

        /// <summary>A lock already broken in this run.</summary>
        public void SetOpen()
        {
            IsOpen = true;
            IsWorking = false;
            Progress = 1f;
        }
    }
}
