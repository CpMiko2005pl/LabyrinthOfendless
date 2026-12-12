using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Traps
{
    /// <summary>
    /// A place for a bell line: the 2 m passage between two corridor nodes, stretched across from
    /// pillar to pillar. Stored canonically from the lower node (East or North), so one passage
    /// has one <see cref="Id"/> whichever way it was found.
    /// </summary>
    public readonly struct TrapSite
    {
        public TrapSite(long id, Vector2Int region, Vector2Int node, MazeDirection direction, int steps)
        {
            Id = id;
            Region = region;
            Node = node;
            Direction = direction;
            Steps = steps;
        }

        /// <summary>Stable identity, in the <see cref="Core.WorldSpot.Id"/> layout with kind 4.</summary>
        public long Id { get; }

        /// <summary>Coordinates of the region the passage lies in.</summary>
        public Vector2Int Region { get; }

        /// <summary>The lower of the two nodes the passage joins.</summary>
        public Vector2Int Node { get; }

        /// <summary><see cref="MazeDirection.East"/> or <see cref="MazeDirection.North"/>.</summary>
        public MazeDirection Direction { get; }

        /// <summary>Corridor steps from the camp's chamber to the far end of the passage (0 for a line the player set).</summary>
        public int Steps { get; }

        /// <summary>The node on the other side of the passage.</summary>
        public Vector2Int Far => MazeDirections.Step(Node, Direction);

        /// <summary>Centre of the passage on the floor, in region space (y = 0).</summary>
        public Vector3 Centre => TrapSites.PassageCentre(Node, Direction);

        /// <summary>Unit vector along the line, across the passage (the corridor runs along the other axis).</summary>
        public Vector3 Across => Direction == MazeDirection.East ? Vector3.forward : Vector3.right;
    }
}
