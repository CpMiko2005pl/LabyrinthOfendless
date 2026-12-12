using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Map
{
    [Serializable]
    public sealed class SketchPage
    {
        public Vector2Int region;
        public List<Vector2Int> visits = new();
        public List<Vector2Int> links = new();
        public List<RectInt> chambers = new();
        public List<Vector3Int> marks = new();
        public Vector2Int lastLink = new(-1, -1);

        public void Visit(RegionData data, Vector2Int node, Vector2Int previous, bool water)
        {
            if (!visits.Contains(node)) visits.Add(node);
            var room = data.GetChamber(node.x, node.y);
            if (room != null && !chambers.Contains(room.Nodes))
            {
                chambers.Add(room.Nodes);
                int mark = room.Kind switch
                {
                    ChamberKind.Start => 1,
                    ChamberKind.Camp => 2,
                    ChamberKind.Cistern => 3,
                    _ => 0
                };
                if (mark != 0) Mark(room.CenterNode, mark);
            }

            if (data.IsHideout(node.x, node.y)) Mark(node, 4);
            for (int i = 0; i < 4; i++)
                if (data.GetGateNode((MazeDirection)i) == node) Mark(node, 5);
            if (water && room?.Kind != ChamberKind.Cistern) Mark(node, 3);

            Vector2Int delta = node - previous;
            if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) != 1) return;
            var direction = delta.x > 0 ? MazeDirection.East : delta.x < 0 ? MazeDirection.West
                : delta.y > 0 ? MazeDirection.North : MazeDirection.South;
            if (!data.IsOpen(previous, direction)) return;
            int a = previous.y * data.NodesX + previous.x;
            int b = node.y * data.NodesX + node.x;
            var link = new Vector2Int(Math.Min(a, b), Math.Max(a, b));
            if (!links.Contains(link)) links.Add(link);
            lastLink = link;
        }

        public int columns;

        private void Mark(Vector2Int node, int kind)
        {
            var mark = new Vector3Int(node.x, node.y, kind);
            if (!marks.Contains(mark)) marks.Add(mark);
        }
    }
}
