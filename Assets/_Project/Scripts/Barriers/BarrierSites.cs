using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Traps;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers
{
    /// <summary>
    /// Where gates and collapses may stand in a region, a pure function of the generated region
    /// and its dressing.
    /// <para>
    /// The rule that keeps the player from being walled in (review 12c, point 2): call an edge of
    /// the maze a <i>bridge</i> when taking it away cuts the region in two, and a <i>loop edge</i>
    /// otherwise. Collapses and every gate on a loop edge (together, the <i>cuts</i>) must leave
    /// the region connected when all of them are removed at once, so a player who has dropped
    /// every collapse and shut every such gate still walks everywhere. A gate on a bridge needs
    /// nothing more: no route leads around it, so whoever shut it from his side stays on that side
    /// and can lift it again, and a closed gate that cuts off a part of the maze never holds
    /// anyone on the wrong side of it. A closed gate lifts only from the side it was shut from
    /// (<see cref="GateState.CanLift"/>); this stays so.
    /// </para>
    /// <para>
    /// A barrier never stands on a bell line or beside a prop of the dressing, a landmark, the
    /// start, a hideout, a chamber (anomalies included) or a dead end (loot, traders, vignettes
    /// and note pages lie in dead ends or beside props).
    /// </para>
    /// </summary>
    public static class BarrierSites
    {
        public const int MaxSites = 6;

        /// <summary>Metres around a prop or landmark in which no barrier stands (note pages lie up to about a metre from their prop).</summary>
        public const float Margin = 1.5f;

        public static List<BarrierSite> Pick(RegionBundle bundle)
        {
            var region = bundle.Region;
            return Pick(region, Occupied(region, bundle.Dressing?.Props, bundle.Landmarks));
        }

        /// <summary>The sites by the maze alone, without the dressing.</summary>
        public static List<BarrierSite> Pick(RegionData region) => Pick(region, null);

        /// <summary>Nodes in <paramref name="occupied"/> are never an end of a barrier.</summary>
        public static List<BarrierSite> Pick(RegionData region, HashSet<Vector2Int> occupied)
        {
            var sites = new List<BarrierSite>(MaxSites);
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

            var cuts = new List<BarrierSite>(MaxSites);
            var isCut = new List<bool>(MaxSites);
            int total = Reach(region, cuts, default, false);
            foreach (int index in order)
            {
                var a = new Vector2Int(2 + index % width, 2 + index / width);
                if (region.GetOpenCount(a.x, a.y) != 2) continue;
                var dir = region.IsOpen(a, MazeDirection.North) ? MazeDirection.North : MazeDirection.East;
                var b = MazeDirections.Step(a, dir);
                if (!region.IsOpen(a, dir) || !region.IsOpen(a, MazeDirections.Opposite(dir))
                    || region.GetOpenCount(b.x, b.y) != 2 || !region.IsOpen(b, dir)
                    || a / MazeMetrics.FragmentNodes != b / MazeMetrics.FragmentNodes
                    || !Clear(region, a) || !Clear(region, b)
                    || occupied != null && (occupied.Contains(a) || occupied.Contains(b))) continue;
                bool nearby = false;
                foreach (var other in sites)
                    if ((other.Node - a).sqrMagnitude < 64) nearby = true;
                if (nearby) continue;
                var site = new BarrierSite(region, a, dir);
                bool loop = Reach(region, cuts, site, true) == total;
                if (!loop && Reach(region, null, site, true) == total) continue;
                if (loop) cuts.Add(site);
                sites.Add(site);
                isCut.Add(loop);
                if (sites.Count == MaxSites) break;
            }
            // Only a cut may fall for good: a bridge has no way round. Keep at least half the sites as gates.
            int remaining = sites.Count / 2;
            for (int i = sites.Count - 1; i >= 0 && remaining > 0; i--)
            {
                if (!isCut[i]) continue;
                var site = sites[i];
                sites[i] = new BarrierSite(region, site.Node, site.Direction, true);
                remaining--;
            }
            return sites;
        }

        /// <summary>True when the edge of the site is a bridge: no other way joins its two ends.</summary>
        public static bool IsBridge(RegionData region, BarrierSite site)
            => Reach(region, null, site, true) < Reach(region, null, default, false);

        /// <summary>
        /// True when every node of the region that was reachable from the start still is with all
        /// of <paramref name="cuts"/> and <paramref name="extra"/> taken away together.
        /// </summary>
        public static bool KeepsRegionConnected(RegionData region, IReadOnlyList<BarrierSite> cuts, BarrierSite extra)
            => Reach(region, cuts, extra, true) == Reach(region, null, default, false);

        // Nodes reachable from the start without the edges of the sites.
        private static int Reach(RegionData region, IReadOnlyList<BarrierSite> cuts, BarrierSite extra, bool useExtra)
        {
            var seen = new bool[region.NodesX * region.NodesY];
            var queue = new Queue<Vector2Int>();
            var start = region.StartNode;
            seen[start.y * region.NodesX + start.x] = true;
            queue.Enqueue(start);
            int reached = 1;
            while (queue.Count > 0)
            {
                var node = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    var direction = (MazeDirection)d;
                    if (!region.IsOpen(node, direction)) continue;
                    var next = MazeDirections.Step(node, direction);
                    if (!region.ContainsNode(next.x, next.y) || seen[next.y * region.NodesX + next.x]) continue;
                    if (useExtra && Joins(extra, node, next)) continue;
                    bool cut = false;
                    if (cuts != null)
                        for (int i = 0; i < cuts.Count && !cut; i++) cut = Joins(cuts[i], node, next);
                    if (cut) continue;
                    seen[next.y * region.NodesX + next.x] = true;
                    reached++;
                    queue.Enqueue(next);
                }
            }
            return reached;
        }

        private static bool Joins(BarrierSite site, Vector2Int from, Vector2Int to)
        {
            var far = MazeDirections.Step(site.Node, site.Direction);
            return from == site.Node && to == far || from == far && to == site.Node;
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

        /// <summary>
        /// Nodes where a barrier would stand on something else: the ends of every passage a bell
        /// line may be stretched across (<see cref="TrapSites"/>, whatever the player's start) and
        /// every node whose cell a prop or a landmark reaches.
        /// </summary>
        public static HashSet<Vector2Int> Occupied(RegionData region, IReadOnlyList<PropPlacement> props,
            IReadOnlyList<Landmark> landmarks)
        {
            var nodes = new HashSet<Vector2Int>();
            if (props != null)
            {
                AddBellLines(region, props, nodes);
                for (int i = 0; i < props.Count; i++)
                    AddReach(region, props[i].Position, Mathf.Max(props[i].Size.x, props[i].Size.z) * 0.5f, nodes);
            }
            if (landmarks != null)
                for (int i = 0; i < landmarks.Count; i++)
                    AddReach(region, landmarks[i].Position, landmarks[i].Width * 0.5f, nodes);
            return nodes;
        }

        /// <summary>Adds the nodes of every cell within <paramref name="radius"/> (plus <see cref="Margin"/>) of a point of the region.</summary>
        public static void AddReach(RegionData region, Vector3 position, float radius, HashSet<Vector2Int> into)
        {
            float reach = MazeMetrics.CellSize * 0.5f + radius + Margin;
            int x0 = Mathf.Max(0, MazeMetrics.WorldToNode(position.x - reach));
            int x1 = Mathf.Min(region.NodesX - 1, MazeMetrics.WorldToNode(position.x + reach));
            int y0 = Mathf.Max(0, MazeMetrics.WorldToNode(position.z - reach));
            int y1 = Mathf.Min(region.NodesY - 1, MazeMetrics.WorldToNode(position.z + reach));
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                var centre = region.GetNodeCenter(x, y);
                if (Mathf.Abs(position.x - centre.x) < reach && Mathf.Abs(position.z - centre.z) < reach)
                    into.Add(new Vector2Int(x, y));
            }
        }

        /// <summary>
        /// Both ends of every passage that <see cref="TrapSites.Plan"/> may choose for a line: open,
        /// on corridor nodes, <see cref="TrapSites.MinSteps"/> to <see cref="TrapSites.MaxSteps"/> corridor steps
        /// from a chamber with a lit fire. Plan keeps only some of them and drops those near the
        /// player's start, so the whole superset is avoided, and the sites do not move with the start.
        /// </summary>
        public static void AddBellLines(RegionData region, IReadOnlyList<PropPlacement> props, HashSet<Vector2Int> into)
        {
            var camps = new List<int>();
            for (int i = 0; i < props.Count; i++)
            {
                var prop = props[i];
                if (prop.Kind == PropKind.FirePit && prop.Lit && prop.Chamber >= 0
                    && prop.Chamber < region.Chambers.Count && !camps.Contains(prop.Chamber))
                    camps.Add(prop.Chamber);
            }
            if (camps.Count == 0) return;

            int width = region.NodesX;
            var steps = new int[width * region.NodesY];
            var queue = new Queue<Vector2Int>();
            foreach (int camp in camps)
            {
                for (int i = 0; i < steps.Length; i++) steps[i] = -1;
                queue.Clear();
                foreach (var node in region.Chambers[camp].Nodes.allPositionsWithin)
                {
                    if (!region.ContainsNode(node.x, node.y)) continue;
                    steps[node.y * width + node.x] = 0;
                    queue.Enqueue(node);
                }
                while (queue.Count > 0)
                {
                    var node = queue.Dequeue();
                    int here = steps[node.y * width + node.x];
                    for (int d = 0; d < 4; d++)
                    {
                        var side = (MazeDirection)d;
                        if (!region.IsOpen(node, side)) continue;
                        var next = MazeDirections.Step(node, side);
                        if (!region.ContainsNode(next.x, next.y) || region.GetChamberIndex(next.x, next.y) >= 0) continue;
                        int index = next.y * width + next.x;
                        if (steps[index] < 0)
                        {
                            if (here >= TrapSites.MaxSteps) continue;
                            steps[index] = here + 1;
                            queue.Enqueue(next);
                        }
                        int far = steps[index];
                        if (here >= 1 && Mathf.Max(here, far) >= TrapSites.MinSteps && far <= TrapSites.MaxSteps
                            && TrapSites.IsPassage(region, node, side))
                        {
                            into.Add(node);
                            into.Add(next);
                        }
                    }
                }
            }
        }
    }
}
