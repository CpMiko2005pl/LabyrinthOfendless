namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>The kinds of fire a prop can carry, from a camp fire down to a lamp wick.</summary>
    public enum FireStyle
    {
        /// <summary>Logs burning on the ground in a ring of stones.</summary>
        Pit = 0,

        /// <summary>Logs burning in an iron basket.</summary>
        Brazier = 1,

        /// <summary>The wrapped head of a wall torch.</summary>
        Torch = 2,

        /// <summary>A small flame behind the glass of a lamp or a lantern.</summary>
        Lamp = 3,
    }
}
