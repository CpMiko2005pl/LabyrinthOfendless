using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Which regions a Shift rebuilds: those the run knows that lie at least
    /// <see cref="MinDistance"/> regions from the player's (so never the player's region nor a
    /// neighbour of it), that are not the region of the hideout of the last save, and of which
    /// nothing is built or wanted. Pure function.
    /// </summary>
    public static class ShiftPlanner
    {
        /// <summary>Regions nearer to the player's than this (counting diagonals as one) never change.</summary>
        public const int MinDistance = 2;

        /// <summary>Distance between two regions in regions, a diagonal step counting as one.</summary>
        public static int Distance(Vector2Int a, Vector2Int b)
        {
            return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        }

        /// <summary>
        /// Fills <paramref name="into"/> with the regions to rebuild, in the order of
        /// <paramref name="known"/>.
        /// </summary>
        /// <param name="known">The regions the run knows.</param>
        /// <param name="player">The player's region.</param>
        /// <param name="safe">The region of the hideout of the last save, if there is one.</param>
        /// <param name="inUse">True for a region of which something is built or wanted; null when none is.</param>
        public static void Plan(IReadOnlyList<Vector2Int> known, Vector2Int player, Vector2Int? safe, Func<Vector2Int, bool> inUse, List<Vector2Int> into)
        {
            into.Clear();
            for (int i = 0; i < known.Count; i++)
            {
                Vector2Int region = known[i];
                if (Distance(region, player) < MinDistance)
                {
                    continue;
                }

                if (safe.HasValue && region == safe.Value)
                {
                    continue;
                }

                if (inUse != null && inUse(region))
                {
                    continue;
                }

                into.Add(region);
            }
        }
    }
}
