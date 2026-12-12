using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Step 2 of generation: opens the chamber interiors, carves corridors through every
    /// other node with a growing-tree algorithm, gives each chamber its doors and finally
    /// makes sure every node can be reached.
    /// </summary>
    internal static class MazeCarver
    {
        public static void Carve(RegionDraft draft, ref MazeRandom rng)
        {
            OpenChamberInteriors(draft);
            CarveCorridors(draft, ref rng);
            PlaceDoors(draft, ref rng);
            EnsureConnected(draft, ref rng);
            ResolveStart(draft);
        }

        private static void OpenChamberInteriors(RegionDraft draft)
        {
            for (int i = 0; i < draft.Chambers.Count; i++)
            {
                Chamber chamber = draft.Chambers[i];
                for (int y = chamber.Y; y < chamber.YMax; y++)
                {
                    for (int x = chamber.X; x < chamber.XMax; x++)
                    {
                        if (x + 1 < chamber.XMax)
                        {
                            draft.Open(x, y, MazeDirection.East);
                        }

                        if (y + 1 < chamber.YMax)
                        {
                            draft.Open(x, y, MazeDirection.North);
                        }
                    }
                }
            }
        }

        // Growing tree: mostly continue from the newest cell (long winding corridors), now
        // and then from a random one (a side branch), with a mild preference for going straight.
        private static void CarveCorridors(RegionDraft draft, ref MazeRandom rng)
        {
            RegionSettings settings = draft.Settings;
            int count = draft.NodeCount;
            int width = draft.NodesX;

            var visited = new bool[count];
            var entry = new sbyte[count];
            int unvisited = 0;
            for (int i = 0; i < count; i++)
            {
                visited[i] = draft.ChamberIndex[i] >= 0;
                entry[i] = -1;
                if (!visited[i])
                {
                    unvisited++;
                }
            }

            var active = new List<int>(count);
            var options = new int[MazeDirections.Count];
            int scan = 0;
            bool first = true;

            while (unvisited > 0)
            {
                int root = -1;
                if (first)
                {
                    first = false;
                    for (int probe = 0; probe < 32 && root < 0; probe++)
                    {
                        int candidate = rng.Range(0, count);
                        if (!visited[candidate])
                        {
                            root = candidate;
                        }
                    }
                }

                // Later trees (pockets cut off by chambers) start at the first free node.
                while (root < 0)
                {
                    if (!visited[scan])
                    {
                        root = scan;
                    }

                    scan++;
                }

                visited[root] = true;
                unvisited--;
                active.Clear();
                active.Add(root);

                while (active.Count > 0)
                {
                    int pick = rng.Chance(settings.NewestPickRatio) ? active.Count - 1 : rng.Range(0, active.Count);
                    int node = active[pick];
                    int x = node % width;
                    int y = node / width;

                    int optionCount = 0;
                    for (int d = 0; d < MazeDirections.Count; d++)
                    {
                        int nx = x + MazeDirections.Dx((MazeDirection)d);
                        int ny = y + MazeDirections.Dy((MazeDirection)d);
                        if (draft.InBounds(nx, ny) && !visited[draft.NodeIndex(nx, ny)])
                        {
                            options[optionCount++] = d;
                        }
                    }

                    if (optionCount == 0)
                    {
                        active.RemoveAt(pick);
                        continue;
                    }

                    int direction = options[rng.Range(0, optionCount)];
                    int straight = entry[node];
                    if (straight >= 0 && rng.Chance(settings.StraightBias))
                    {
                        for (int i = 0; i < optionCount; i++)
                        {
                            if (options[i] == straight)
                            {
                                direction = straight;
                                break;
                            }
                        }
                    }

                    draft.Open(x, y, (MazeDirection)direction);
                    int next = draft.NodeIndex(x + MazeDirections.Dx((MazeDirection)direction), y + MazeDirections.Dy((MazeDirection)direction));
                    visited[next] = true;
                    unvisited--;
                    entry[next] = (sbyte)direction;
                    active.Add(next);
                }
            }
        }

        // One door per side at most, and doors that join separate parts of the maze first.
        private static void PlaceDoors(RegionDraft draft, ref MazeRandom rng)
        {
            int count = draft.NodeCount;
            int width = draft.NodesX;
            var parent = new int[count];
            for (int i = 0; i < count; i++)
            {
                parent[i] = i;
            }

            for (int i = 0; i < count; i++)
            {
                int x = i % width;
                int y = i / width;
                if (draft.IsOpen(x, y, MazeDirection.East))
                {
                    Union(parent, i, i + 1);
                }

                if (draft.IsOpen(x, y, MazeDirection.North))
                {
                    Union(parent, i, i + width);
                }
            }

            var candidates = new List<int>(32);
            var joining = new List<int>(32);

            for (int c = 0; c < draft.Chambers.Count; c++)
            {
                Chamber chamber = draft.Chambers[c];
                bool singleEntrance = chamber.SingleEntrance;
                int desired = singleEntrance ? 1 : DesiredDoorCount(chamber, draft.Settings, ref rng);
                int usedSides = 0;

                // The player wakes facing the Beacon, so the start chamber opens north if it can.
                bool northOnly = singleEntrance && HasCandidate(draft, chamber, MazeDirection.North);

                for (int door = 0; door < desired; door++)
                {
                    candidates.Clear();
                    joining.Clear();
                    for (int d = 0; d < MazeDirections.Count; d++)
                    {
                        if ((usedSides & (1 << d)) != 0 || (northOnly && d != (int)MazeDirection.North))
                        {
                            continue;
                        }

                        CollectSide(draft, chamber, (MazeDirection)d, parent, candidates, joining);
                    }

                    List<int> pool = joining.Count > 0 ? joining : candidates;
                    if (pool.Count == 0)
                    {
                        break;
                    }

                    int chosen = pool[rng.Range(0, pool.Count)];
                    if (chamber.WakeNode.HasValue && northOnly)
                    {
                        int column = chamber.WakeNode.Value.x;
                        chosen = (draft.NodeIndex(column, chamber.YMax - 1) << 2) | (int)MazeDirection.North;
                    }
                    int node = chosen >> 2;
                    var direction = (MazeDirection)(chosen & 3);
                    int x = node % width;
                    int y = node / width;
                    draft.Open(x, y, direction);
                    Union(parent, node, draft.NodeIndex(x + MazeDirections.Dx(direction), y + MazeDirections.Dy(direction)));
                    usedSides |= 1 << (int)direction;
                }
            }
        }

        private static int DesiredDoorCount(Chamber chamber, RegionSettings settings, ref MazeRandom rng)
        {
            int area = chamber.Width * chamber.Height;
            int low;
            int high;
            if (area <= 9)
            {
                low = 1;
                high = 2;
            }
            else if (area <= 20)
            {
                low = 1;
                high = 3;
            }
            else if (area <= 36)
            {
                low = 2;
                high = 4;
            }
            else
            {
                low = 3;
                high = 4;
            }

            return Mathf.Clamp(rng.Range(low, high + 1), 1, settings.MaxDoorsPerChamber);
        }

        private static bool HasCandidate(RegionDraft draft, Chamber chamber, MazeDirection side)
        {
            var candidates = new List<int>(8);
            CollectSide(draft, chamber, side, null, candidates, null);
            return candidates.Count > 0;
        }

        // Candidates are packed as nodeIndex * 4 + direction.
        private static void CollectSide(RegionDraft draft, Chamber chamber, MazeDirection side, int[] parent, List<int> candidates, List<int> joining)
        {
            int dx = MazeDirections.Dx(side);
            int dy = MazeDirections.Dy(side);
            bool alongX = dy != 0;
            int length = alongX ? chamber.Width : chamber.Height;

            for (int i = 0; i < length; i++)
            {
                int x = alongX ? chamber.X + i : (dx > 0 ? chamber.XMax - 1 : chamber.X);
                int y = alongX ? (dy > 0 ? chamber.YMax - 1 : chamber.Y) : chamber.Y + i;
                int nx = x + dx;
                int ny = y + dy;
                if (!draft.InBounds(nx, ny) || draft.ChamberIndex[draft.NodeIndex(nx, ny)] >= 0)
                {
                    continue;
                }

                int inside = draft.NodeIndex(x, y);
                int packed = inside * 4 + (int)side;
                candidates.Add(packed);
                if (joining != null && Find(parent, inside) != Find(parent, draft.NodeIndex(nx, ny)))
                {
                    joining.Add(packed);
                }
            }
        }

        // Safety net: flood from the start and open walls until nothing is left out.
        private static void EnsureConnected(RegionDraft draft, ref MazeRandom rng)
        {
            int count = draft.NodeCount;
            int width = draft.NodesX;
            var reached = new bool[count];
            var queue = new int[count];
            var frontier = new List<int>(64);
            Vector2Int entry = draft.Gates[(int)MazeDirection.South];
            int origin = draft.NodeIndex(entry.x, entry.y);

            while (true)
            {
                System.Array.Clear(reached, 0, count);
                int head = 0;
                int tail = 0;
                queue[tail++] = origin;
                reached[origin] = true;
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
                        if (!reached[next])
                        {
                            reached[next] = true;
                            queue[tail++] = next;
                        }
                    }
                }

                if (tail == count)
                {
                    return;
                }

                // Prefer joining corridor to corridor; touch chambers only when nothing else works.
                frontier.Clear();
                int bestRank = int.MaxValue;
                for (int i = 0; i < tail; i++)
                {
                    int node = queue[i];
                    int x = node % width;
                    int y = node / width;
                    for (int d = 0; d < MazeDirections.Count; d++)
                    {
                        int nx = x + MazeDirections.Dx((MazeDirection)d);
                        int ny = y + MazeDirections.Dy((MazeDirection)d);
                        if (!draft.InBounds(nx, ny))
                        {
                            continue;
                        }

                        int next = draft.NodeIndex(nx, ny);
                        if (reached[next])
                        {
                            continue;
                        }

                        int rank = EdgeRank(draft, node) + EdgeRank(draft, next);
                        if (rank < bestRank)
                        {
                            bestRank = rank;
                            frontier.Clear();
                        }

                        if (rank == bestRank)
                        {
                            frontier.Add(node * 4 + d);
                        }
                    }
                }

                if (frontier.Count == 0)
                {
                    return;
                }

                int chosen = frontier[rng.Range(0, frontier.Count)];
                int from = chosen >> 2;
                draft.Open(from % width, from / width, (MazeDirection)(chosen & 3));
            }
        }

        private static int EdgeRank(RegionDraft draft, int node)
        {
            int chamberIndex = draft.ChamberIndex[node];
            if (chamberIndex < 0)
            {
                return 0;
            }

            Chamber chamber = draft.Chambers[chamberIndex];
            if (chamber.SingleEntrance)
            {
                return chamber.Doors.Count == 0 ? 1 : 100;
            }

            return chamber.Doors.Count < draft.Settings.MaxDoorsPerChamber ? 1 : 10;
        }

        // In the home region the player stands at the far side of the start chamber, looking
        // at its door. Every other region is entered through its south gate.
        private static void ResolveStart(RegionDraft draft)
        {
            Chamber start = draft.Chambers.Count > 0 ? draft.Chambers[0] : null;
            if (start == null || start.Kind != ChamberKind.Start)
            {
                draft.StartNode = draft.Gates[(int)MazeDirection.South];
                draft.StartFacing = MazeDirection.North;
                return;
            }

            if (start.Doors.Count == 0)
            {
                draft.StartNode = new Vector2Int(start.X, start.Y);
                draft.StartFacing = MazeDirection.North;
                return;
            }

            MazeDoor door = start.Doors[0];
            Vector2Int node = door.InsideNode;
            MazeDirection back = MazeDirections.Opposite(door.Direction);
            while (start.Contains(MazeDirections.Step(node, back)))
            {
                node = MazeDirections.Step(node, back);
            }

            draft.StartNode = node;
            draft.StartFacing = door.Direction;
        }

        private static int Find(int[] parent, int node)
        {
            while (parent[node] != node)
            {
                parent[node] = parent[parent[node]];
                node = parent[node];
            }

            return node;
        }

        private static void Union(int[] parent, int a, int b)
        {
            int rootA = Find(parent, a);
            int rootB = Find(parent, b);
            if (rootA != rootB)
            {
                parent[rootB] = rootA;
            }
        }
    }
}
