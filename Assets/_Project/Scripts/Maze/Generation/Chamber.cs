using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// An open space in the maze: a rectangle of nodes with every interior wall removed.
    /// </summary>
    public sealed class Chamber
    {
        private readonly List<MazeDoor> _doors = new List<MazeDoor>(4);

        internal Chamber(int index, ChamberKind kind, RectInt nodes)
        {
            Index = index;
            Kind = kind;
            Nodes = nodes;
        }

        /// <summary>Position in <see cref="RegionData.Chambers"/>.</summary>
        public int Index { get; }

        public ChamberKind Kind { get; private set; }

        public AnomalyKind Anomaly { get; internal set; }
        public Vector2Int? WakeNode { get; internal set; }

        internal bool SingleEntrance => Kind == ChamberKind.Start || Kind == ChamberKind.Anomaly;

        // Connectivity repairs take precedence over a secret room in very tight layouts.
        internal void ValidateAnomaly(RegionDraft draft)
        {
            if (Kind != ChamberKind.Anomaly) return;
            if (Doors.Count != 1 || draft.MainRoute.Exists(Contains))
            {
                Kind = ChamberKind.Courtyard;
                Anomaly = AnomalyKind.None;
                WakeNode = null;
            }
        }

        /// <summary>The rectangle of nodes the chamber covers.</summary>
        public RectInt Nodes { get; }

        public int X => Nodes.xMin;

        public int Y => Nodes.yMin;

        public int Width => Nodes.width;

        public int Height => Nodes.height;

        /// <summary>One past the last node column.</summary>
        public int XMax => Nodes.xMax;

        /// <summary>One past the last node row.</summary>
        public int YMax => Nodes.yMax;

        /// <summary>The ways in and out, between one and four of them.</summary>
        public IReadOnlyList<MazeDoor> Doors => _doors;

        /// <summary>The node nearest to the middle of the chamber.</summary>
        public Vector2Int CenterNode => new Vector2Int(X + (Width - 1) / 2, Y + (Height - 1) / 2);

        /// <summary>Minimum corner of the open floor, in metres from the region corner.</summary>
        public Vector3 WorldMin => new Vector3(
            MazeMetrics.TileMin(MazeMetrics.NodeToTile(X)), 0f, MazeMetrics.TileMin(MazeMetrics.NodeToTile(Y)));

        /// <summary>Maximum corner of the open floor, in metres from the region corner.</summary>
        public Vector3 WorldMax => new Vector3(
            MazeMetrics.TileMax(MazeMetrics.NodeToTile(XMax - 1)), 0f, MazeMetrics.TileMax(MazeMetrics.NodeToTile(YMax - 1)));

        public Vector3 WorldCenter => (WorldMin + WorldMax) * 0.5f;

        /// <summary>Extent of the open floor along X and Z, in metres.</summary>
        public Vector2 WorldSize
        {
            get
            {
                Vector3 size = WorldMax - WorldMin;
                return new Vector2(size.x, size.z);
            }
        }

        public bool Contains(int x, int y)
        {
            return x >= X && x < XMax && y >= Y && y < YMax;
        }

        public bool Contains(Vector2Int node)
        {
            return Contains(node.x, node.y);
        }

        internal void AddDoor(MazeDoor door)
        {
            if (!_doors.Contains(door))
            {
                _doors.Add(door);
            }
        }
    }
}
