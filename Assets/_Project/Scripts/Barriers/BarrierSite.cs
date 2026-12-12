using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers
{
    public readonly struct BarrierSite
    {
        public readonly Vector2Int Node;
        public readonly MazeDirection Direction;
        public readonly long Id;
        public readonly bool Collapse;
        public readonly FragmentKey Fragment;

        public BarrierSite(RegionData region, Vector2Int node, MazeDirection direction, bool collapse = false)
        {
            Node = node;
            Collapse = collapse;
            Direction = direction;
            long prefix = MazeHash.Hash(region.WorldSeed, region.Coordinates.x, region.Coordinates.y, 0x42415252);
            Id = WorldLayout.VersionedId((prefix << 32) | (uint)(node.x << 16 | node.y << 2 | (int)direction), region.Version);
            Fragment = new FragmentKey(region.Coordinates, node / MazeMetrics.FragmentNodes);
        }

        public Vector3 Position(RegionData region) => region.RegionToWorld(region.GetNodeCenter(Node)
            + MazeDirections.ToVector3(Direction) * (MazeMetrics.NodePitch * 0.5f));
    }
}
