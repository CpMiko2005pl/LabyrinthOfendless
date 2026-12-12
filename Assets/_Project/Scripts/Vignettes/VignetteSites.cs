using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Trade;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// Picks the vignettes of a region (DESIGN 14.3): one or two, each in a dead end that holds
    /// nothing else (not the start or near it, no loot, no hideout, no enemy, no trader, not in a
    /// chamber, no dressing in the way), two of them never the same kind and never side by side.
    /// Bare paving wins over dead ends gone under soil and grass: a fire pit or a bedroll does
    /// not lie in a lawn.
    /// A pure function of the region, so it is the same on every visit; a region rebuilt by the
    /// Shift gets new ones.
    /// </summary>
    public static class VignetteSites
    {
        /// <summary>Share of regions that get a second vignette.</summary>
        public const float SecondChance = 0.5f;

        /// <summary>No vignette this close to the start node (in nodes, either way).</summary>
        public const int StartClearance = 3;

        /// <summary>Two vignettes of a region lie at least this many nodes apart (either way).</summary>
        public const int Spacing = 4;

        /// <summary>Least and most days counted in chalk.</summary>
        public const int MinDays = 6;
        public const int MaxDays = 43;

        /// <summary>How much an overgrown dead end loses against bare ones, per unit of soil weight.</summary>
        public const float SoilPenalty = 2f;

        private const int Salt = 0x56474E54; // "VGNT"

        /// <summary>
        /// As <see cref="Pick(RegionData, List{VignetteSite})"/>, and also passes over dead ends
        /// where the region's dressing or a landmark stands and the trader's dead end with its
        /// dressing check.
        /// </summary>
        public static void Pick(RegionBundle bundle, List<VignetteSite> into)
        {
            Pick(bundle, null, into);
        }

        /// <summary>As <see cref="Pick(RegionBundle, List{VignetteSite})"/>, with the region's vegetation field when one is at hand.</summary>
        public static void Pick(RegionBundle bundle, VegetationField field, List<VignetteSite> into)
        {
            into.Clear();
            if (bundle == null)
            {
                return;
            }

            Vector2Int? trader = TraderSites.TryPick(bundle, out TraderSite site) ? site.Node : (Vector2Int?)null;
            Pick(bundle.Region, field ?? new VegetationField(bundle.Region, VegetationSettings.Default), trader, node => IsCluttered(bundle, node), into);
        }

        public static void Pick(RegionData region, List<VignetteSite> into)
        {
            into.Clear();
            if (region == null)
            {
                return;
            }

            Vector2Int? trader = TraderSites.TryPick(region, out TraderSite site) ? site.Node : (Vector2Int?)null;
            Pick(region, new VegetationField(region, VegetationSettings.Default), trader, null, into);
        }

        /// <summary>
        /// The vignette's identity. A region rebuilt by the Shift (<see cref="RegionData.Version"/>)
        /// has new vignettes with new ids.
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

        /// <summary>Soil weight averaged over the floor of a node, 0 bare paving to 1 all earth and grass.</summary>
        public static float Overgrowth(RegionData region, VegetationField field, Vector2Int node)
        {
            Vector3 centre = region.GetNodeCenter(node);
            int cx = Mathf.RoundToInt(centre.x);
            int cz = Mathf.RoundToInt(centre.z);
            float sum = 0f;
            for (int dz = -2; dz <= 2; dz += 2)
            {
                for (int dx = -2; dx <= 2; dx += 2)
                {
                    sum += field.SoilWeight(cx + dx, cz + dz);
                }
            }

            return sum / 9f;
        }

        private static void Pick(RegionData region, VegetationField field, Vector2Int? trader, System.Func<Vector2Int, bool> cluttered, List<VignetteSite> into)
        {
            into.Clear();
            if (region == null)
            {
                return;
            }

            int seed = MazeHash.Combine(region.Seed, Salt);
            int wanted = MazeHash.Value01(seed, 0, 0, 1) < SecondChance ? 2 : 1;
            int firstKind = (int)(MazeHash.Hash(seed, 0, 0, 2) % VignetteCatalog.KindCount);
            IReadOnlyList<Vector2Int> deadEnds = region.DeadEnds;

            for (int pick = 0; pick < wanted; pick++)
            {
                int best = -1;
                float bestValue = float.MaxValue;
                MazeDirection bestWall = default;
                for (int i = 0; i < deadEnds.Count; i++)
                {
                    Vector2Int node = deadEnds[i];
                    if (!IsFree(region, node) || node == trader || TooClose(node, into)
                        || !TryBackWall(region, node, out MazeDirection wall)
                        || (cluttered != null && cluttered(node)))
                    {
                        continue;
                    }

                    float value = MazeHash.Value01(seed, node.x, node.y, pick + 3) + SoilPenalty * Overgrowth(region, field, node);
                    if (value < bestValue)
                    {
                        bestValue = value;
                        best = i;
                        bestWall = wall;
                    }
                }

                if (best < 0)
                {
                    return;
                }

                Vector2Int chosen = deadEnds[best];
                var kind = (VignetteKind)((firstKind + pick * (1 + (int)(MazeHash.Hash(seed, 0, 0, 4) % (VignetteCatalog.KindCount - 1)))) % VignetteCatalog.KindCount);
                uint look = MazeHash.Hash(seed, chosen.x, chosen.y, 5);
                int days = MinDays + (int)(look % (uint)(MaxDays - MinDays + 1));
                into.Add(new VignetteSite(IdOf(region, chosen), region.Coordinates, chosen, bestWall, kind, (look & 0x100000) != 0, days));
            }
        }

        private static bool TooClose(Vector2Int node, List<VignetteSite> taken)
        {
            for (int i = 0; i < taken.Count; i++)
            {
                Vector2Int other = taken[i].Node;
                if (Mathf.Abs(other.x - node.x) < Spacing && Mathf.Abs(other.y - node.y) < Spacing)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsFree(RegionData region, Vector2Int node)
        {
            Vector2Int start = region.StartNode;
            bool nearStart = Mathf.Abs(node.x - start.x) <= StartClearance && Mathf.Abs(node.y - start.y) <= StartClearance;
            return region.IsDeadEnd(node.x, node.y)
                && !nearStart
                && region.GetChamberIndex(node.x, node.y) < 0
                && !region.IsHideout(node.x, node.y)
                && !Contains(region.LootNodes, node)
                && !Contains(region.EnemySpawnNodes, node)
                && !IsGateNode(region, node);
        }

        private static bool IsGateNode(RegionData region, Vector2Int node)
        {
            for (int d = 0; d < 4; d++)
            {
                if (region.GetGateNode((MazeDirection)d) == node)
                {
                    return true;
                }
            }

            return false;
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
