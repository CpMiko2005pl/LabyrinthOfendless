using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Trade
{
    /// <summary>Where a trader waits: the back wall of a dead end, in region space.</summary>
    public readonly struct TraderSite
    {
        public TraderSite(long id, Vector2Int region, Vector2Int node, MazeDirection wall)
        {
            Id = id;
            Region = region;
            Node = node;
            Wall = wall;
        }

        /// <summary>The same for the same world seed, region and node, on every machine.</summary>
        public long Id { get; }

        public Vector2Int Region { get; }

        /// <summary>The dead end the trader's wall closes.</summary>
        public Vector2Int Node { get; }

        /// <summary>Side of <see cref="Node"/> the slot is in: the wall facing whoever walks in.</summary>
        public MazeDirection Wall { get; }

        /// <summary>The fragment the dead end lies in.</summary>
        public Vector2Int Fragment => new Vector2Int(Node.x / MazeMetrics.FragmentNodes, Node.y / MazeMetrics.FragmentNodes);

        /// <summary>The face of the back wall at the middle of the dead end, on the floor, in region space.</summary>
        public Vector3 WallFace(RegionData region)
        {
            return region.GetNodeCenter(Node) + MazeDirections.ToVector3(Wall) * (MazeMetrics.CellSize * 0.5f);
        }
    }

    /// <summary>
    /// Picks the trader of a region: at most one, never in the region where the player wakes,
    /// in a dead end that holds nothing else (no loot, no hideout, no enemy, not the start,
    /// not in a chamber). A pure function of the region, so it is the same on every visit.
    /// </summary>
    public static class TraderSites
    {
        /// <summary>Share of regions (after the first) that have a trader.</summary>
        public const float Chance = 0.6f;

        private const int Salt = 0x54524144; // "TRAD"

        /// <summary>
        /// As <see cref="TryPick(RegionData, out TraderSite)"/>, and also passes over dead ends
        /// where the region's dressing or a landmark stands, so nothing hides the slot.
        /// </summary>
        public static bool TryPick(RegionBundle bundle, out TraderSite site)
        {
            if (bundle == null)
            {
                site = default;
                return false;
            }

            return TryPick(bundle.Region, node => IsCluttered(bundle, node), out site);
        }

        public static bool TryPick(RegionData region, out TraderSite site)
        {
            return TryPick(region, null, out site);
        }

        // Something of the dressing within the cell of the dead end, or reaching into it.
        private static bool IsCluttered(RegionBundle bundle, Vector2Int node)
        {
            Vector3 centre = bundle.Region.GetNodeCenter(node);
            const float half = MazeMetrics.CellSize * 0.5f;
            if (bundle.Dressing != null)
            {
                IReadOnlyList<PropPlacement> props = bundle.Dressing.Props;
                for (int i = 0; i < props.Count; i++)
                {
                    if (Reaches(props[i].Position, Mathf.Max(props[i].Size.x, props[i].Size.z) * 0.5f, centre, half))
                    {
                        return true;
                    }
                }
            }

            IReadOnlyList<Landmark> landmarks = bundle.Landmarks;
            for (int i = 0; landmarks != null && i < landmarks.Count; i++)
            {
                if (Reaches(landmarks[i].Position, landmarks[i].Width * 0.5f, centre, half))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Reaches(Vector3 position, float radius, Vector3 centre, float half)
        {
            return Mathf.Abs(position.x - centre.x) < half + radius && Mathf.Abs(position.z - centre.z) < half + radius;
        }

        private static bool TryPick(RegionData region, System.Func<Vector2Int, bool> cluttered, out TraderSite site)
        {
            site = default;
            if (region == null || region.IsHome)
            {
                return false;
            }

            int seed = MazeHash.Combine(region.Seed, Salt);
            if (MazeHash.Value01(seed, 0, 0, 1) >= Chance)
            {
                return false;
            }

            IReadOnlyList<Vector2Int> deadEnds = region.DeadEnds;
            int best = -1;
            float bestValue = float.MaxValue;
            MazeDirection bestWall = default;
            for (int i = 0; i < deadEnds.Count; i++)
            {
                Vector2Int node = deadEnds[i];
                if (!IsFree(region, node) || !TryBackWall(region, node, out MazeDirection wall)
                    || (cluttered != null && cluttered(node)))
                {
                    continue;
                }

                float value = MazeHash.Value01(seed, node.x, node.y);
                if (value < bestValue)
                {
                    bestValue = value;
                    best = i;
                    bestWall = wall;
                }
            }

            if (best < 0)
            {
                return false;
            }

            Vector2Int chosen = deadEnds[best];
            site = new TraderSite(IdOf(region, chosen), region.Coordinates, chosen, bestWall);
            return true;
        }

        /// <summary>
        /// The trader's identity, under which <see cref="TradeLedger"/> counts its deals. A region
        /// rebuilt by the Shift (<see cref="RegionData.Version"/>) has a new trader, never the
        /// old one's ledger; version 0 keeps the ids of older saves.
        /// </summary>
        public static long IdOf(RegionData region, Vector2Int node)
        {
            unchecked
            {
                long regionPart = MazeHash.Hash(region.WorldSeed, region.Coordinates.x, region.Coordinates.y, Salt);
                long id = (regionPart << 32) | (uint)((node.x & 0xFFFF) << 16 | (node.y & 0xFFFF));
                return WorldLayout.VersionedId(id, region.Version);
            }
        }

        private static bool IsFree(RegionData region, Vector2Int node)
        {
            return region.IsDeadEnd(node.x, node.y)
                && node != region.StartNode
                && region.GetChamberIndex(node.x, node.y) < 0
                && !region.IsHideout(node.x, node.y)
                && !Contains(region.LootNodes, node)
                && !Contains(region.EnemySpawnNodes, node);
        }

        // The wall opposite the only way in.
        private static bool TryBackWall(RegionData region, Vector2Int node, out MazeDirection wall)
        {
            for (int d = 0; d < 4; d++)
            {
                var open = (MazeDirection)d;
                if (region.IsOpen(node, open))
                {
                    wall = MazeDirections.Opposite(open);
                    return !region.IsOpen(node, wall);
                }
            }

            wall = default;
            return false;
        }

        private static bool Contains(IReadOnlyList<Vector2Int> nodes, Vector2Int node)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                if (nodes[i] == node)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
