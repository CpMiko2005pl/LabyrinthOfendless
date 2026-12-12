using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers.Tests
{
    /// <summary>
    /// Plays the barriers of a region through every order the player can use them in and looks
    /// for a state he cannot leave. The maze is folded into the pieces that remain when the
    /// edges of the sites are removed; the player stands in one piece. Moves: cross a site edge
    /// that is not fallen and not a closed gate, shut an open gate from the side he stands on,
    /// lift a closed gate from the side it was shut from (the only side <see cref="GateState.CanLift"/>
    /// allows), strike a collapse down from either end. He enters at any exit. Hunters that pry a
    /// gate open only add moves, so they are left out.
    /// </summary>
    internal static class RouteChecker
    {
        public static string FindTrap(RegionData region, IReadOnlyList<BarrierSite> sites)
        {
            int width = region.NodesX;
            var piece = new int[width * region.NodesY];
            for (int i = 0; i < piece.Length; i++) piece[i] = -1;
            int pieces = Label(region, sites, piece, region.StartNode, 0);
            foreach (var site in sites)
            {
                var far = MazeDirections.Step(site.Node, site.Direction);
                if (piece[site.Node.y * width + site.Node.x] < 0) pieces = Label(region, sites, piece, site.Node, pieces);
                if (piece[far.y * width + far.x] < 0) pieces = Label(region, sites, piece, far, pieces);
            }

            var exit = new bool[pieces];
            exit[piece[region.StartNode.y * width + region.StartNode.x]] = true;
            for (int d = 0; d < 4; d++)
            {
                var gate = region.GetGateNode((MazeDirection)d);
                if (region.ContainsNode(gate.x, gate.y) && piece[gate.y * width + gate.x] >= 0)
                    exit[piece[gate.y * width + gate.x]] = true;
            }

            var from = new List<int>();
            var to = new List<int>();
            var collapse = new List<bool>();
            foreach (var site in sites)
            {
                var far = MazeDirections.Step(site.Node, site.Direction);
                int a = piece[site.Node.y * width + site.Node.x], b = piece[far.y * width + far.x];
                if (a == b) continue; // a loop edge inside one piece blocks nothing
                from.Add(a);
                to.Add(b);
                collapse.Add(site.Collapse);
            }
            int k = from.Count;
            int power = 1;
            for (int i = 0; i < k; i++) power *= 3;
            int total = pieces * power;
            var seen = new bool[total];
            var back = new List<int>[total];
            var queue = new Queue<int>();
            for (int p = 0; p < pieces; p++)
                if (exit[p]) { seen[p] = true; queue.Enqueue(p); }

            var next = new List<int>();
            while (queue.Count > 0)
            {
                int state = queue.Dequeue();
                int at = state % pieces, code = state / pieces;
                next.Clear();
                int scale = 1;
                for (int i = 0; i < k; i++, scale *= 3)
                {
                    int digit = code / scale % 3;
                    bool here = at == from[i], there = at == to[i];
                    if (!here && !there) continue;
                    if (collapse[i])
                    {
                        if (digit == 0) next.Add(at + pieces * (code + scale)); // strike it down
                        continue;
                    }
                    if (digit == 0)
                    {
                        next.Add((here ? to[i] : from[i]) + pieces * code); // walk through the open gate
                        next.Add(at + pieces * (code + scale * (here ? 1 : 2))); // shut it behind him
                    }
                    else if (digit == (here ? 1 : 2)) next.Add(at + pieces * (code - scale * digit)); // lift it from the shut side
                }
                // A standing collapse can be crossed both ways.
                scale = 1;
                for (int i = 0; i < k; i++, scale *= 3)
                {
                    if (!collapse[i] || code / scale % 3 != 0) continue;
                    if (at == from[i]) next.Add(to[i] + pieces * code);
                    else if (at == to[i]) next.Add(from[i] + pieces * code);
                }
                foreach (int target in next)
                {
                    (back[target] ??= new List<int>()).Add(state);
                    if (seen[target]) continue;
                    seen[target] = true;
                    queue.Enqueue(target);
                }
            }

            // Every state he can be in must lead back to an exit piece.
            var good = new bool[total];
            for (int s = 0; s < total; s++)
                if (seen[s] && exit[s % pieces]) { good[s] = true; queue.Enqueue(s); }
            while (queue.Count > 0)
            {
                int state = queue.Dequeue();
                if (back[state] == null) continue;
                foreach (int source in back[state])
                {
                    if (good[source]) continue;
                    good[source] = true;
                    queue.Enqueue(source);
                }
            }
            for (int s = 0; s < total; s++)
            {
                if (!seen[s] || good[s]) continue;
                int code = s / pieces;
                string text = "trapped in piece " + s % pieces + " with";
                for (int i = 0; i < k; i++, code /= 3)
                    text += " " + (collapse[i] ? "collapse" : "gate") + i + "=" + code % 3;
                return text;
            }
            return null;
        }

        private static int Label(RegionData region, IReadOnlyList<BarrierSite> sites, int[] piece, Vector2Int start, int label)
        {
            int width = region.NodesX;
            var queue = new Queue<Vector2Int>();
            piece[start.y * width + start.x] = label;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var node = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    if (!region.IsOpen(node, (MazeDirection)d)) continue;
                    var next = MazeDirections.Step(node, (MazeDirection)d);
                    if (!region.ContainsNode(next.x, next.y) || piece[next.y * width + next.x] >= 0) continue;
                    bool cut = false;
                    foreach (var site in sites)
                    {
                        var far = MazeDirections.Step(site.Node, site.Direction);
                        if (node == site.Node && next == far || node == far && next == site.Node) cut = true;
                    }
                    if (cut) continue;
                    piece[next.y * width + next.x] = label;
                    queue.Enqueue(next);
                }
            }
            return label + 1;
        }
    }
}
