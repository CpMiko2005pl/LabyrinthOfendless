using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers.Tests
{
    /// <summary>
    /// The site selection as gpt1 wrote it (commit cdb8f42), kept to show that the route checker
    /// finds the soft-lock of review 12c point 2 and that the new rule removes it. Its detour check
    /// counts every gate as open.
    /// </summary>
    internal static class LegacyBarrierSites
    {
        public static List<BarrierSite> Pick(RegionData region)
        {
            var sites = new List<BarrierSite>(6);
            int seed = MazeHash.Combine(region.Seed, 0x42415252);
            var random = new System.Random(seed);
            int width = region.NodesX - 4;
            int count = width * (region.NodesY - 4);
            if (width <= 0 || count <= 0) return sites;
            var order = new int[count];
            for (int i = 0; i < count; i++)
            {
                int j = random.Next(i + 1);
                order[i] = order[j];
                order[j] = i;
            }

            foreach (int index in order)
            {
                var a = new Vector2Int(2 + index % width, 2 + index / width);
                if (region.GetOpenCount(a.x, a.y) != 2) continue;
                var dir = region.IsOpen(a, MazeDirection.North) ? MazeDirection.North : MazeDirection.East;
                var b = MazeDirections.Step(a, dir);
                if (!region.IsOpen(a, dir) || !region.IsOpen(a, MazeDirections.Opposite(dir))
                    || region.GetOpenCount(b.x, b.y) != 2 || !region.IsOpen(b, dir)
                    || a / MazeMetrics.FragmentNodes != b / MazeMetrics.FragmentNodes
                    || !Clear(region, a) || !Clear(region, b)) continue;
                bool nearby = false;
                foreach (var other in sites)
                    if ((other.Node - a).sqrMagnitude < 64) nearby = true;
                if (nearby) continue;
                sites.Add(new BarrierSite(region, a, dir));
                if (sites.Count == 6) break;
            }
            int remaining = sites.Count / 2;
            for (int i = sites.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var site = sites[i];
                if (!HasDetour(region, sites, site)) continue;
                sites[i] = new BarrierSite(region, site.Node, site.Direction, true);
                remaining--;
            }
            return sites;
        }

        public static bool HasDetour(RegionData region, List<BarrierSite> sites, BarrierSite candidate)
        {
            var target = MazeDirections.Step(candidate.Node, candidate.Direction);
            var seen = new bool[region.NodesX, region.NodesY];
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(candidate.Node);
            seen[candidate.Node.x, candidate.Node.y] = true;
            while (queue.Count > 0)
            {
                var node = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    var direction = (MazeDirection)d;
                    if (!region.IsOpen(node, direction)) continue;
                    var next = MazeDirections.Step(node, direction);
                    if (!region.ContainsNode(next.x, next.y) || seen[next.x, next.y]) continue;
                    bool blocked = false;
                    foreach (var site in sites)
                    {
                        if (!site.Collapse && site.Id != candidate.Id) continue;
                        if ((node == site.Node && direction == site.Direction) ||
                            (next == site.Node && MazeDirections.Opposite(direction) == site.Direction))
                        {
                            blocked = true;
                            break;
                        }
                    }
                    if (blocked) continue;
                    if (next == target) return true;
                    seen[next.x, next.y] = true;
                    queue.Enqueue(next);
                }
            }
            return false;
        }

        private static bool Clear(RegionData region, Vector2Int node)
        {
            if ((node - region.StartNode).sqrMagnitude < 36) return false;
            for (int x = node.x - 2; x <= node.x + 2; x++)
            for (int y = node.y - 2; y <= node.y + 2; y++)
            {
                if (!region.ContainsNode(x, y) || region.IsHideout(x, y)
                    || region.GetChamberIndex(x, y) >= 0 || region.IsDeadEnd(x, y)) return false;
            }
            return true;
        }
    }
}
