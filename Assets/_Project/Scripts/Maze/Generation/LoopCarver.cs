using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Step 3 of generation: turns a share of the dead ends into loops by opening one more
    /// wall in each, so that a chase has somewhere to go. Openings that create long loops
    /// are preferred; loops of four nodes are never made, because they would dissolve the
    /// pillar between them and leave an accidental room.
    /// </summary>
    internal static class LoopCarver
    {
        private const int ShortestLoop = 6;

        public static void Carve(RegionDraft draft, ref MazeRandom rng)
        {
            RegionSettings settings = draft.Settings;
            int count = draft.NodeCount;
            int width = draft.NodesX;

            var deadEnds = new List<int>(512);
            for (int i = 0; i < count; i++)
            {
                if (draft.ChamberIndex[i] < 0 && draft.Degree(i) == 1)
                {
                    deadEnds.Add(i);
                }
            }

            draft.DeadEndCountBeforeLoops = deadEnds.Count;
            int remaining = Mathf.RoundToInt(deadEnds.Count * settings.DeadEndRemovalRatio);
            if (remaining <= 0)
            {
                return;
            }

            for (int i = deadEnds.Count - 1; i > 0; i--)
            {
                int j = rng.Range(0, i + 1);
                int swap = deadEnds[i];
                deadEnds[i] = deadEnds[j];
                deadEnds[j] = swap;
            }

            // The search is bounded: anything farther than this simply counts as "a long loop".
            int searchDepth = Mathf.Max(settings.MinLoopLength * 4, 48);
            var stamp = new int[count];
            var distance = new int[count];
            var queue = new int[count];
            int stampValue = 0;

            for (int pass = 0; pass < 2 && remaining > 0; pass++)
            {
                int minLoop = pass == 0 ? Mathf.Max(settings.MinLoopLength, ShortestLoop) : ShortestLoop;

                for (int i = 0; i < deadEnds.Count && remaining > 0; i++)
                {
                    int node = deadEnds[i];
                    if (draft.Degree(node) != 1)
                    {
                        continue;
                    }

                    stampValue++;
                    Search(draft, node, searchDepth, stamp, distance, queue, stampValue);

                    int x = node % width;
                    int y = node / width;
                    int bestDirection = -1;
                    int bestNeighbour = -1;
                    float bestScore = -1f;

                    for (int d = 0; d < MazeDirections.Count; d++)
                    {
                        if ((draft.OpenMask[node] & (1 << d)) != 0)
                        {
                            continue;
                        }

                        int nx = x + MazeDirections.Dx((MazeDirection)d);
                        int ny = y + MazeDirections.Dy((MazeDirection)d);
                        if (!draft.InBounds(nx, ny))
                        {
                            continue;
                        }

                        int neighbour = draft.NodeIndex(nx, ny);
                        int chamberIndex = draft.ChamberIndex[neighbour];
                        if (chamberIndex >= 0)
                        {
                            // The start chamber keeps its single exit; no chamber gets a fifth door.
                            Chamber chamber = draft.Chambers[chamberIndex];
                            if (chamber.Kind == ChamberKind.Start || chamber.Doors.Count >= settings.MaxDoorsPerChamber)
                            {
                                continue;
                            }
                        }

                        int steps = stamp[neighbour] == stampValue ? distance[neighbour] : searchDepth + 1;
                        int loop = steps + 1;
                        if (loop < minLoop)
                        {
                            continue;
                        }

                        float score = loop + rng.NextFloat();
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestDirection = d;
                            bestNeighbour = neighbour;
                        }
                    }

                    if (bestDirection < 0)
                    {
                        continue;
                    }

                    bool neighbourWasDeadEnd = draft.ChamberIndex[bestNeighbour] < 0 && draft.Degree(bestNeighbour) == 1;
                    draft.Open(x, y, (MazeDirection)bestDirection);
                    remaining -= neighbourWasDeadEnd ? 2 : 1;
                }
            }
        }

        // Breadth-first search limited to a number of steps.
        private static void Search(RegionDraft draft, int origin, int maxSteps, int[] stamp, int[] distance, int[] queue, int stampValue)
        {
            int width = draft.NodesX;
            int head = 0;
            int tail = 0;
            queue[tail++] = origin;
            stamp[origin] = stampValue;
            distance[origin] = 0;

            while (head < tail)
            {
                int node = queue[head++];
                int steps = distance[node];
                if (steps >= maxSteps)
                {
                    continue;
                }

                int mask = draft.OpenMask[node];
                if ((mask & 1) != 0)
                {
                    Visit(node + width, steps + 1, stamp, distance, queue, ref tail, stampValue);
                }

                if ((mask & 2) != 0)
                {
                    Visit(node + 1, steps + 1, stamp, distance, queue, ref tail, stampValue);
                }

                if ((mask & 4) != 0)
                {
                    Visit(node - width, steps + 1, stamp, distance, queue, ref tail, stampValue);
                }

                if ((mask & 8) != 0)
                {
                    Visit(node - 1, steps + 1, stamp, distance, queue, ref tail, stampValue);
                }
            }
        }

        private static void Visit(int node, int steps, int[] stamp, int[] distance, int[] queue, ref int tail, int stampValue)
        {
            if (stamp[node] == stampValue)
            {
                return;
            }

            stamp[node] = stampValue;
            distance[node] = steps;
            queue[tail++] = node;
        }
    }
}
