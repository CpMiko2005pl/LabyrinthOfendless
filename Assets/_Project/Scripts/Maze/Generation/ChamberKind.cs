namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>What a chamber is meant to become once it is dressed.</summary>
    public enum ChamberKind
    {
        /// <summary>The small room in which the player wakes up.</summary>
        Start = 0,

        /// <summary>A paved square with a dead tree, a well or a statue.</summary>
        Courtyard = 1,

        /// <summary>Tall grass and flowers; a place to hide.</summary>
        Garden = 2,

        /// <summary>A field of rubble from fallen walls; plenty of cover.</summary>
        Rubble = 3,

        /// <summary>A pond with reeds; water slows and makes noise.</summary>
        Cistern = 4,

        /// <summary>Tents, a fire pit and crates.</summary>
        Camp = 5,
        Anomaly = 6,
    }
}
