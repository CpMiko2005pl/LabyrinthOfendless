using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// The region while it is being generated: mutable arrays that the generation steps fill
    /// in one after another. <see cref="RegionData"/> takes them over when the work is done.
    /// </summary>
    internal sealed class RegionDraft
    {
        private static readonly byte[] s_bitCount = { 0, 1, 1, 2, 1, 2, 2, 3, 1, 2, 2, 3, 2, 3, 3, 4 };

        public readonly int Seed;
        public readonly RegionSettings Settings;
        public readonly int NodesX;
        public readonly int NodesY;
        public readonly int NodeCount;
        public readonly int TilesX;
        public readonly int TilesY;

        /// <summary>Per node: one bit per <see cref="MazeDirection"/> whose edge is open.</summary>
        public readonly byte[] OpenMask;

        /// <summary>Per node: index of the chamber it belongs to, or -1 for a corridor.</summary>
        public readonly short[] ChamberIndex;

        public readonly List<Chamber> Chambers = new List<Chamber>(32);

        public Vector2Int StartNode;
        public MazeDirection StartFacing = MazeDirection.North;
        public Vector2Int GateNode;

        public int DeadEndCountBeforeLoops;
        public int[] PathSteps;
        public bool[] DeadEnd;
        public bool[] OnMainRoute;
        public List<Vector2Int> MainRoute = new List<Vector2Int>();
        public List<Vector2Int> DeadEnds = new List<Vector2Int>();
        public List<Vector2Int> EnemySpawnNodes = new List<Vector2Int>();
        public List<Vector2Int> LootNodes = new List<Vector2Int>();

        public bool[] Floor;
        public float[] WallHeight;
        public float[] SkyOpenness;

        public RegionDraft(int seed, RegionSettings settings)
        {
            Seed = seed;
            Settings = settings;
            NodesX = settings.NodesX;
            NodesY = settings.NodesY;
            NodeCount = NodesX * NodesY;
            TilesX = NodesX * 2 + 1;
            TilesY = NodesY * 2 + 1;
            OpenMask = new byte[NodeCount];
            ChamberIndex = new short[NodeCount];
            for (int i = 0; i < NodeCount; i++)
            {
                ChamberIndex[i] = -1;
            }
        }

        public int NodeIndex(int x, int y)
        {
            return y * NodesX + x;
        }

        public bool InBounds(int x, int y)
        {
            return x >= 0 && y >= 0 && x < NodesX && y < NodesY;
        }

        public bool IsOpen(int x, int y, MazeDirection direction)
        {
            return (OpenMask[y * NodesX + x] & (1 << (int)direction)) != 0;
        }

        /// <summary>Number of open edges of a node.</summary>
        public int Degree(int nodeIndex)
        {
            return s_bitCount[OpenMask[nodeIndex] & 15];
        }

        /// <summary>
        /// Opens the edge from a node in a direction. When the edge joins a chamber to
        /// something outside it, the chamber records a door.
        /// </summary>
        public void Open(int x, int y, MazeDirection direction)
        {
            int nx = x + MazeDirections.Dx(direction);
            int ny = y + MazeDirections.Dy(direction);
            int a = NodeIndex(x, y);
            int b = NodeIndex(nx, ny);
            int bit = 1 << (int)direction;
            if ((OpenMask[a] & bit) != 0)
            {
                return;
            }

            MazeDirection back = MazeDirections.Opposite(direction);
            OpenMask[a] |= (byte)bit;
            OpenMask[b] |= (byte)(1 << (int)back);

            int chamberA = ChamberIndex[a];
            int chamberB = ChamberIndex[b];
            if (chamberA == chamberB)
            {
                return;
            }

            if (chamberA >= 0)
            {
                Chambers[chamberA].AddDoor(new MazeDoor(new Vector2Int(x, y), direction));
            }

            if (chamberB >= 0)
            {
                Chambers[chamberB].AddDoor(new MazeDoor(new Vector2Int(nx, ny), back));
            }
        }
    }
}
