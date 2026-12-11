namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// The four ways out of a node. North is +Z in the world, the way to the Beacon;
    /// East is +X.
    /// </summary>
    public enum MazeDirection
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3,
    }
}
