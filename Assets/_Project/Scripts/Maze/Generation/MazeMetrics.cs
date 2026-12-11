using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Fixed units of the maze and the conversions between nodes, tiles and metres.
    /// A node is one 4 m cell plus one 2 m wall strip. A region of N nodes is rasterised to
    /// 2N+1 tiles per axis: even tile indices are wall strips, odd ones are cell strips.
    /// </summary>
    public static class MazeMetrics
    {
        /// <summary>Width of a corridor, in metres.</summary>
        public const float CellSize = 4f;

        /// <summary>Thickness of a wall, in metres.</summary>
        public const float WallThickness = 2f;

        /// <summary>Distance between the centres of two neighbouring nodes, in metres.</summary>
        public const float NodePitch = CellSize + WallThickness;

        /// <summary>A fragment is the unit of mesh building: this many nodes along each axis.</summary>
        public const int FragmentNodes = 8;

        /// <summary>Tiles per fragment along each axis (the last fragment owns one more).</summary>
        public const int FragmentTiles = FragmentNodes * 2;

        /// <summary>Side of a fragment, in metres.</summary>
        public const float FragmentSize = FragmentNodes * NodePitch;

        /// <summary>Tile index of the floor tile of a node.</summary>
        public static int NodeToTile(int node)
        {
            return node * 2 + 1;
        }

        /// <summary>True for the 2 m strips that hold wall slabs and pillars.</summary>
        public static bool IsWallStrip(int tile)
        {
            return (tile & 1) == 0;
        }

        /// <summary>Lower bound of a tile along its axis, in metres from the region corner.</summary>
        public static float TileMin(int tile)
        {
            return (tile >> 1) * NodePitch + ((tile & 1) == 0 ? 0f : WallThickness);
        }

        public static float TileSize(int tile)
        {
            return (tile & 1) == 0 ? WallThickness : CellSize;
        }

        public static float TileMax(int tile)
        {
            return TileMin(tile) + TileSize(tile);
        }

        public static float TileCenter(int tile)
        {
            return TileMin(tile) + TileSize(tile) * 0.5f;
        }

        /// <summary>Centre of a node along one axis, in metres from the region corner.</summary>
        public static float NodeCenter(int node)
        {
            return node * NodePitch + WallThickness + CellSize * 0.5f;
        }

        /// <summary>Tile that contains a coordinate. May be out of range for points outside the region.</summary>
        public static int WorldToTile(float metres)
        {
            int node = Mathf.FloorToInt(metres / NodePitch);
            float rest = metres - node * NodePitch;
            return node * 2 + (rest >= WallThickness ? 1 : 0);
        }

        /// <summary>
        /// Node whose 6 m band contains a coordinate. The wall strip on the low side of a
        /// cell counts as part of that node.
        /// </summary>
        public static int WorldToNode(float metres)
        {
            return Mathf.FloorToInt(metres / NodePitch);
        }
    }
}
