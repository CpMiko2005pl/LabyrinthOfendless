namespace LabyrinthOfEndless.Entity
{
    /// <summary>What the schedule needs to know about the run at one moment.</summary>
    public readonly struct OnoConditions
    {
        public OnoConditions(float runSeconds, float darkness, float visibilityRange, int depth, bool inStartRegion)
        {
            RunSeconds = runSeconds;
            Darkness = darkness;
            VisibilityRange = visibilityRange;
            Depth = depth;
            InStartRegion = inStartRegion;
        }

        /// <summary>Seconds since the run (the scene) started.</summary>
        public float RunSeconds { get; }

        /// <summary><c>Atmosphere.Darkness</c>: 0 by day, 1 in deep night.</summary>
        public float Darkness { get; }

        /// <summary><c>Atmosphere.VisibilityRange</c>, metres.</summary>
        public float VisibilityRange { get; }

        /// <summary>Regions toward the Beacon from where the player woke.</summary>
        public int Depth { get; }

        /// <summary>True in the region where the player woke.</summary>
        public bool InStartRegion { get; }
    }
}
