namespace LabyrinthOfEndless.Weapons
{
    /// <summary>What the player asks of the pistol in one frame.</summary>
    public struct PistolInputFrame
    {
        /// <summary>True only in the frame the fire button went down: one shot per click.</summary>
        public bool FirePressed;

        public bool AimHeld;

        /// <summary>True only in the frame the reload key went down.</summary>
        public bool ReloadPressed;

        public bool ReloadHeld;
    }
}
