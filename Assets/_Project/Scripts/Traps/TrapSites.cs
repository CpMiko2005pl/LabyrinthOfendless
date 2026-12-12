using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Traps
{
    /// <summary>
    /// Where the hunters stretch their bell lines: across corridor passages two to five steps out
    /// from every camp with a lit fire, one or two per camp on different ways in. A pure function
    /// of the generated region, so the same seed always gives the same lines. None lies within
    /// <see cref="StartClearance"/> of where the player woke.
    /// </summary>
    public static class TrapSites
    {
        /// <summary>The kind field of the spot id (0 enemies, 1 loot, 2 hideouts, 3 notes).</summary>
        public const int SpotKind = 4;

        /// <summary>No hunter line this close (straight line) to where the player woke.</summary>
        public const float StartClearance = 150f;

        /// <summary>Lines go on passages whose far node is this many corridor steps from the camp...</summary>
        public const int MinSteps = 2;

        /// <summary>...and no farther than this.</summary>
        public const int MaxSteps = 5;

        private const int Salt = 0x7A11;

        private static readonly MazeDirection[] Sides =
            { MazeDirection.North, MazeDirection.East, MazeDirection.South, MazeDirection.West };

        /// <summary>The bell lines of one region, best first per camp.</summary>
        public static List<TrapSite> Plan(RegionBundle bundle, Vector2 startAbsolute)
        {
            var sites = new List<TrapSite>();
            RegionData region = bundle.Region;
            IReadOnlyList<PropPlacement> props = bundle.Dressing.Props;
            var camps = new List<int>();
            for (int i = 0; i < props.Count; i++)
            {
                PropPlacement prop = props[i];
                if (prop.Kind == PropKind.FirePit && prop.Lit && prop.Chamber >= 0
                    && prop.Chamber < region.Chambers.Count && !camps.Contains(prop.Chamber))
                {
                    camps.Add(prop.Chamber);
                }
            }

            if (camps.Count == 0)
            {
                return sites;
            }

            int count = region.NodesX * region.NodesY;
            var steps = new int[count];
            var branch = new int[count];
            var queue = new Queue<Vector2Int>();
            var candidates = new List<(TrapSite site, int branch, uint rank)>();
            float clearance = StartClearance * StartClearance;
            for (int c = 0; c < camps.Count; c++)
            {
                Chamber chamber = region.Chambers[camps[c]];
                for (int i = 0; i < count; i++)
                {
                    steps[i] = -1;
                    branch[i] = -1;
                }

                queue.Clear();
                candidates.Clear();
                foreach (Vector2Int node in chamber.Nodes.allPositionsWithin)
                {
                    if (region.ContainsNode(node.x, node.y))
                    {
                        steps[node.y * region.NodesX + node.x] = 0;
                        queue.Enqueue(node);
                    }
                }

                while (queue.Count > 0)
                {
                    Vector2Int node = queue.Dequeue();
                    int here = steps[node.y * region.NodesX + node.x];
                    if (here >= MaxSteps)
                    {
                        continue;
                    }

                    for (int s = 0; s < Sides.Length; s++)
                    {
                        MazeDirection side = Sides[s];
                        if (!region.IsOpen(node, side))
                        {
                            continue;
                        }

                        Vector2Int next = MazeDirections.Step(node, side);
                        if (!region.ContainsNode(next.x, next.y) || region.GetChamberIndex(next.x, next.y) >= 0)
                        {
                            continue;
                        }

                        int index = next.y * region.NodesX + next.x;
                        if (steps[index] >= 0)
                        {
                            continue;
                        }

                        steps[index] = here + 1;
                        branch[index] = here == 0 ? index : branch[node.y * region.NodesX + node.x];
                        queue.Enqueue(next);
                        if (here >= 1 && here + 1 >= MinSteps && IsPassage(region, node, side))
                        {
                            TrapSite site = Make(region, node, side, here + 1);
                            Vector3 centre = site.Centre;
                            Vector2 absolute = region.AbsoluteOrigin + new Vector2(centre.x, centre.z);
                            if ((absolute - startAbsolute).sqrMagnitude >= clearance)
                            {
                                uint rank = MazeHash.Hash(MazeHash.Combine(region.WorldSeed, Salt), region.Coordinates.x,
                                    region.Coordinates.y, (int)(site.Id & 0xFFFFF));
                                candidates.Add((site, branch[index], rank));
                            }
                        }
                    }
                }

                candidates.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) : a.site.Id.CompareTo(b.site.Id));
                uint campRoll = MazeHash.Hash(MazeHash.Combine(region.WorldSeed, Salt + 1), region.Coordinates.x,
                    region.Coordinates.y, camps[c]);
                int wanted = region.Coordinates.y >= 3 ? 2 : 1 + (int)(campRoll & 1u);
                int firstBranch = -1;
                for (int i = 0; i < candidates.Count && wanted > 0; i++)
                {
                    (TrapSite site, int way, uint _) = candidates[i];
                    if (way == firstBranch || Contains(sites, site.Id))
                    {
                        continue;
                    }

                    sites.Add(site);
                    firstBranch = way;
                    wanted--;
                }
            }

            return sites;
        }

        /// <summary>
        /// True when a line may be stretched across the passage from <paramref name="node"/> toward
        /// <paramref name="side"/>: open, between two corridor nodes inside the region, not a gate,
        /// not a hideout doorway and not into a hideout room.
        /// </summary>
        public static bool IsPassage(RegionData region, Vector2Int node, MazeDirection side)
        {
            Vector2Int far = MazeDirections.Step(node, side);
            if (!region.IsOpen(node, side) || !region.ContainsNode(far.x, far.y)
                || region.GetChamberIndex(node.x, node.y) >= 0 || region.GetChamberIndex(far.x, far.y) >= 0
                || region.IsHideout(node.x, node.y) || region.IsHideout(far.x, far.y))
            {
                return false;
            }

            Vector2Int tile = PassageTile(node, side);
            return !region.IsGateTile(tile.x, tile.y) && !region.IsBoundaryTile(tile.x, tile.y)
                && !region.IsHideoutDoorTile(tile.x, tile.y);
        }

        /// <summary>
        /// A site for the passage, stored from its lower node. Its id carries the region's version,
        /// so a region the Shift rebuilt never shares a line (taken down or set) with its old layout.
        /// </summary>
        public static TrapSite Make(RegionData region, Vector2Int node, MazeDirection side, int steps)
        {
            Canonical(ref node, ref side);
            long id = WorldLayout.VersionedId(MakeId(region.Coordinates, node, side, region.NodesX), region.Version);
            return new TrapSite(id, region.Coordinates, node, side, steps);
        }

        public static long MakeId(Vector2Int region, Vector2Int node, MazeDirection side, int nodesX)
        {
            Canonical(ref node, ref side);
            int index = ((node.y * nodesX + node.x) << 2) | (int)side;
            return ((long)(region.x & 0xFFFFF) << 44)
                | ((long)(region.y & 0xFFFFF) << 24)
                | ((long)SpotKind << 20)
                | (uint)(index & 0xFFFFF);
        }

        /// <summary>The wall-strip tile the passage lies on.</summary>
        public static Vector2Int PassageTile(Vector2Int node, MazeDirection side)
        {
            Canonical(ref node, ref side);
            return side == MazeDirection.East
                ? new Vector2Int(MazeMetrics.NodeToTile(node.x) + 1, MazeMetrics.NodeToTile(node.y))
                : new Vector2Int(MazeMetrics.NodeToTile(node.x), MazeMetrics.NodeToTile(node.y) + 1);
        }

        /// <summary>Centre of the passage on the floor, in region space.</summary>
        public static Vector3 PassageCentre(Vector2Int node, MazeDirection side)
        {
            Vector2Int tile = PassageTile(node, side);
            return new Vector3(MazeMetrics.TileCenter(tile.x), 0f, MazeMetrics.TileCenter(tile.y));
        }

        private static void Canonical(ref Vector2Int node, ref MazeDirection side)
        {
            if (side == MazeDirection.West || side == MazeDirection.South)
            {
                node = MazeDirections.Step(node, side);
                side = MazeDirections.Opposite(side);
            }
        }

        private static bool Contains(List<TrapSite> sites, long id)
        {
            for (int i = 0; i < sites.Count; i++)
            {
                if (sites[i].Id == id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
