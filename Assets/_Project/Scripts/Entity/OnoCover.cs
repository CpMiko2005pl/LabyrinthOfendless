namespace LabyrinthOfEndless.Entity
{
    /// <summary>What hides the player from Ono right now.</summary>
    public enum OnoCover
    {
        /// <summary>Nothing: it keeps coming.</summary>
        None,

        /// <summary>Standing in water deep enough to lose the trail.</summary>
        Water,

        /// <summary>Crouched and still in tall grass.</summary>
        Grass,

        /// <summary>Inside a hideout behind a barred door: it comes to the door and waits outside.</summary>
        Hideout
    }
}
