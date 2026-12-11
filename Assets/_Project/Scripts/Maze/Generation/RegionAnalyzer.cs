using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Step 4 of generation: measures the finished maze. Walking distance from the start
    /// for every node, the main route from the start to the gate, and the dead ends.
    /// </summary>
    internal static class RegionAnalyzer
    {
        public static void Analyze(RegionDraft draft)
        {
            int count = draft.NodeCount;
            int width = draft.NodesX;
            var steps = new int[count];
            var previous = new int[count];
            var queue = new int[count];
            for (int i = 0; i < count; i++)
            {
                steps[i] = -1;
                previous[i] = -1;
            }

            int origin = draft.NodeIndex(draft.StartNode.x, draft.StartNode.y);
            int head = 0;
            int tail = 0;
            queue[tail++] = origin;
            steps[origin] = 0;

            while (head < tail)
            {
                int node = queue[head++];
                int x = node % width;
                int y = node / width;
                for (int d = 0; d < MazeDirections.Count; d++)
                {
                    if ((draft.OpenMask[node] & (1 << d)) == 0)
                    {
                        continue;
                    }

                    int next = draft.NodeIndex(x + MazeDirections.Dx((MazeDirection)d), y + MazeDirections.Dy((MazeDirection)d));
                    if (steps[next] < 0)
                    {
                        steps[next] = steps[node] + 1;
                        previous[next] = node;
                        queue[tail++] = next;
                    }
                }
            }

            draft.PathSteps = steps;

            draft.OnMainRoute = new bool[count];
            draft.MainRoute.Clear();
            int cursor = draft.NodeIndex(draft.GateNode.x, draft.GateNode.y);
            if (steps[cursor] >= 0)
            {
                while (cursor >= 0)
                {
                    draft.OnMainRoute[cursor] = true;
                    draft.MainRoute.Add(new Vector2Int(cursor % width, cursor / width));
                    cursor = previous[cursor];
                }

                draft.MainRoute.Reverse();
            }

            draft.DeadEnd = new bool[count];
            draft.DeadEnds.Clear();
            for (int i = 0; i < count; i++)
            {
                if (draft.ChamberIndex[i] < 0 && draft.Degree(i) == 1)
                {
                    draft.DeadEnd[i] = true;
                    draft.DeadEnds.Add(new Vector2Int(i % width, i / width));
                }
            }
        }
    }
}
