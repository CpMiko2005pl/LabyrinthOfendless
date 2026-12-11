using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>Helpers for <see cref="MazeDirection"/>.</summary>
    public static class MazeDirections
    {
        public const int Count = 4;

        /// <summary>Step along X in node coordinates.</summary>
        public static int Dx(MazeDirection direction)
        {
            switch (direction)
            {
                case MazeDirection.East: return 1;
                case MazeDirection.West: return -1;
                default: return 0;
            }
        }

        /// <summary>Step along Y in node coordinates (world Z).</summary>
        public static int Dy(MazeDirection direction)
        {
            switch (direction)
            {
                case MazeDirection.North: return 1;
                case MazeDirection.South: return -1;
                default: return 0;
            }
        }

        public static MazeDirection Opposite(MazeDirection direction)
        {
            return (MazeDirection)(((int)direction + 2) & 3);
        }

        public static Vector2Int Step(Vector2Int node, MazeDirection direction)
        {
            return new Vector2Int(node.x + Dx(direction), node.y + Dy(direction));
        }

        /// <summary>Horizontal unit vector in world space.</summary>
        public static Vector3 ToVector3(MazeDirection direction)
        {
            return new Vector3(Dx(direction), 0f, Dy(direction));
        }
    }
}
