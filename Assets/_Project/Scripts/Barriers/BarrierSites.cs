using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers
{
    public static class BarrierSites
    {
        public static List<BarrierSite> Pick(RegionData region)
        {
            var sites = new List<BarrierSite>(6);
            int seed = MazeHash.Combine(region.Seed, 0x42415252);
            // Visit every interior cell once in a shuffled order. Traders occupy dead ends.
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
            return sites;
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
