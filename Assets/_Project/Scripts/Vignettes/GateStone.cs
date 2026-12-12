using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// A block of fallen masonry beside a gate, on the near side, with a chalk stroke for each
    /// earlier attempt at this world that got through this gate and no farther.
    /// </summary>
    public readonly struct GateStone
    {
        /// <summary>How far in from the edge of the gate's node the block's middle lies, metres.</summary>
        public const float Inset = 0.75f;

        /// <summary>How far to the side of the way through the block's middle lies, metres.</summary>
        public const float Aside = 1.3f;

        public GateStone(long id, Vector2Int region, MazeDirection side, Vector2Int node, int count, bool left)
        {
            Id = id;
            Region = region;
            Side = side;
            Node = node;
            Count = count;
            Left = left;
        }

        public long Id { get; }

        /// <summary>The region the block stands in: the one before the gate.</summary>
        public Vector2Int Region { get; }

        /// <summary>The wall of <see cref="Region"/> the gate is in.</summary>
        public MazeDirection Side { get; }

        /// <summary>The node at the gate.</summary>
        public Vector2Int Node { get; }

        public int Count { get; }

        /// <summary>The block stands to the left of the way through, seen from inside the region.</summary>
        public bool Left { get; }

        public Vector2Int Fragment => new Vector2Int(Node.x / MazeMetrics.FragmentNodes, Node.y / MazeMetrics.FragmentNodes);

        /// <summary>Where the block stands on the floor, in region space.</summary>
        public Vector3 Position(RegionData region)
        {
            Vector3 toGate = MazeDirections.ToVector3(Side);
            Vector3 right = Vector3.Cross(Vector3.up, toGate);
            return region.GetNodeCenter(Node) + toGate * (MazeMetrics.CellSize * 0.5f - Inset) + right * (Left ? -Aside : Aside);
        }
    }
}
