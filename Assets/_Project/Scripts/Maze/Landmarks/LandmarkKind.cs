namespace LabyrinthOfEndless.Maze.Landmarks
{
    /// <summary>What rises above the walls so that a place can be told from afar.</summary>
    public enum LandmarkKind
    {
        /// <summary>A watchtower standing on a junction of walls, whole up to its battlements.</summary>
        Tower = 0,

        /// <summary>A tower whose top has come down on one side.</summary>
        BrokenTower = 1,

        /// <summary>A great dead tree that has outgrown the dead end it stands in.</summary>
        GreatTree = 2,
    }
}
