using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// How the regions of the endless world lie next to each other. Regions form a square
    /// grid without end in every direction; a region is known by its integer coordinates,
    /// +Y of which points at the Beacon (world +Z). Neighbours share the boundary wall between
    /// them, and every shared edge has exactly one gateway.
    /// <para>
    /// Everything here is a pure function of the world seed and the coordinates, so two
    /// neighbours work out their common gate without knowing each other, and nothing depends
    /// on the order in which regions are visited.
    /// </para>
    /// <para>
    /// "Onward" means north: the main route of every region leads from the gate in its south
    /// wall to the gate in its north wall, so the chain of regions (x, 0), (x, 1), (x, 2) ...
    /// walks toward the Beacon while its gates wander east and west. The gates in the east
    /// and west walls are side passages into the neighbouring columns.
    /// </para>
    /// </summary>
    public static class WorldLayout
    {
        private const int RegionSalt = 0x52454749;
        private const int NorthGateSalt = 0x47415445;
        private const int EastGateSalt = 0x47415446;
        private const int VersionSalt = 0x56455253;

        /// <summary>The region in which the player wakes.</summary>
        public static readonly Vector2Int Home = Vector2Int.zero;

        /// <summary>Seed of a region: the world seed hashed with the region's coordinates.</summary>
        public static int RegionSeed(int worldSeed, Vector2Int region)
        {
            return unchecked((int)MazeHash.Hash(worldSeed, region.x, region.y, RegionSalt));
        }

        /// <summary>
        /// Seed of one version of a region. The labyrinth rebuilds regions far behind the player
        /// (the Shift): each rebuild raises the region's version, and the version goes into the
        /// seed of everything inside the region. Version 0 is the region as it was first made
        /// and has exactly the seed of <see cref="RegionSeed(int, Vector2Int)"/>. The gates never
        /// take part: they come from the shared edge alone (<see cref="NorthGateColumn"/>,
        /// <see cref="EastGateRow"/>), so a rebuilt region still meets its neighbours.
        /// </summary>
        public static int RegionSeed(int worldSeed, Vector2Int region, int version)
        {
            int seed = RegionSeed(worldSeed, region);
            return version == 0 ? seed : unchecked((int)MazeHash.Hash(seed, version, VersionSalt));
        }

        /// <summary>
        /// Makes the identity of a place (a <c>WorldSpot.Id</c> and the like: region x in bits
        /// 44-63, region y in bits 24-43) belong to one version of its region, so that what was
        /// taken or killed in the old layout is not remembered for a place of the new one.
        /// Version 0 leaves the identity as it was. The version goes into the top bits of the
        /// region x field, which only collide for regions 4096 apart.
        /// </summary>
        public static long VersionedId(long id, int version)
        {
            return version == 0 ? id : id ^ ((long)(version & 0xFF) << 56);
        }

        /// <summary>
        /// Position of the gate in the north wall of a region, as a node column. It lies in the
        /// middle half of the edge. The region to the north has its south gate at the same column.
        /// </summary>
        public static int NorthGateColumn(int worldSeed, Vector2Int region, int nodesX)
        {
            return MiddleHalf(MazeHash.Hash(worldSeed, region.x, region.y, NorthGateSalt), nodesX);
        }

        /// <summary>
        /// Position of the gate in the east wall of a region, as a node row. The region to the
        /// east has its west gate at the same row.
        /// </summary>
        public static int EastGateRow(int worldSeed, Vector2Int region, int nodesY)
        {
            return MiddleHalf(MazeHash.Hash(worldSeed, region.x, region.y, EastGateSalt), nodesY);
        }

        /// <summary>
        /// The node of a region that stands at its gate on the given side: the last node before
        /// the boundary wall.
        /// </summary>
        public static Vector2Int GateNode(int worldSeed, Vector2Int region, MazeDirection side, int nodesX, int nodesY)
        {
            switch (side)
            {
                case MazeDirection.North:
                    return new Vector2Int(NorthGateColumn(worldSeed, region, nodesX), nodesY - 1);
                case MazeDirection.South:
                    return new Vector2Int(NorthGateColumn(worldSeed, new Vector2Int(region.x, region.y - 1), nodesX), 0);
                case MazeDirection.East:
                    return new Vector2Int(nodesX - 1, EastGateRow(worldSeed, region, nodesY));
                default:
                    return new Vector2Int(0, EastGateRow(worldSeed, new Vector2Int(region.x - 1, region.y), nodesY));
            }
        }

        /// <summary>The region on the other side of an edge.</summary>
        public static Vector2Int Neighbour(Vector2Int region, MazeDirection side)
        {
            return new Vector2Int(region.x + MazeDirections.Dx(side), region.y + MazeDirections.Dy(side));
        }

        /// <summary>
        /// The region that contains an absolute position (metres from the minimum corner of
        /// the home region), for regions of the given pitch.
        /// </summary>
        public static Vector2Int RegionAt(double absoluteX, double absoluteZ, float pitchX, float pitchZ)
        {
            return new Vector2Int((int)System.Math.Floor(absoluteX / pitchX), (int)System.Math.Floor(absoluteZ / pitchZ));
        }

        private static int MiddleHalf(uint hash, int nodes)
        {
            int low = nodes / 4;
            int high = nodes - nodes / 4;
            return low + (int)(hash % (uint)Mathf.Max(1, high - low));
        }
    }
}
