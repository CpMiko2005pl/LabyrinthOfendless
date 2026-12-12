using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// Where a player taken by the Cultists wakes: a dead end off the main route in the same
    /// region, some distance from where they were taken. Never a hideout (locked or not), the
    /// start, a chamber or a place where enemies appear; the node centre is always floor, so
    /// nobody wakes in a wall. The caller adds what the scene knows (NavMesh, water, props).
    /// </summary>
    public static class WakePlaces
    {
        /// <summary>The player wakes at least this far from where they were taken (straight line), metres.</summary>
        public const float MinDistance = 35f;

        /// <summary>... and at most this far, metres.</summary>
        public const float MaxDistance = 120f;

        /// <summary>The distance preferred: far enough to be lost, near enough to find the way back, metres.</summary>
        public const float IdealDistance = 60f;

        /// <summary>Water deeper than this at the wake place rules it out (well below the knee), metres.</summary>
        public const float MaxWaterDepth = 0.3f;

        /// <summary>True when a node may be a wake place at all, whatever the distance.</summary>
        public static bool IsCandidate(RegionData region, Vector2Int node)
        {
            return region.ContainsNode(node.x, node.y)
                && region.IsDeadEnd(node.x, node.y)
                && !region.IsOnMainRoute(node.x, node.y)
                && !region.IsHideout(node.x, node.y)
                && node != region.StartNode
                && region.GetChamberIndex(node.x, node.y) < 0
                && !Contains(region.EnemySpawnNodes, node)
                && !NextToHideout(region, node);
        }

        /// <summary>
        /// Candidate dead ends for a player taken at <paramref name="takenAt"/> (region space),
        /// best first: those whose distance is nearest <see cref="IdealDistance"/>. Fills
        /// <paramref name="into"/>; <paramref name="usable"/> may veto a node (scene checks).
        /// </summary>
        public static void Rank(RegionData region, Vector3 takenAt, List<Vector2Int> into, Func<Vector2Int, bool> usable = null)
        {
            into.Clear();
            if (region == null)
            {
                return;
            }

            IReadOnlyList<Vector2Int> deadEnds = region.DeadEnds;
            for (int i = 0; i < deadEnds.Count; i++)
            {
                Vector2Int node = deadEnds[i];
                float distance = Flat(region.GetNodeCenter(node) - takenAt);
                if (distance < MinDistance || distance > MaxDistance || !IsCandidate(region, node)
                    || (usable != null && !usable(node)))
                {
                    continue;
                }

                into.Add(node);
            }

            into.Sort((a, b) =>
            {
                float da = Mathf.Abs(Flat(region.GetNodeCenter(a) - takenAt) - IdealDistance);
                float db = Mathf.Abs(Flat(region.GetNodeCenter(b) - takenAt) - IdealDistance);
                int order = da.CompareTo(db);
                return order != 0 ? order : a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y);
            });
        }

        /// <summary>The way out of a dead end: the player wakes facing it.</summary>
        public static Vector3 WayOut(RegionData region, Vector2Int node)
        {
            for (int d = 0; d < 4; d++)
            {
                var direction = (MazeDirection)d;
                if (region.IsOpen(node, direction))
                {
                    return MazeDirections.ToVector3(direction);
                }
            }

            return Vector3.forward;
        }

        // A locked hideout next door would let a sleeper be heard pounding on; keep clear of them.
        private static bool NextToHideout(RegionData region, Vector2Int node)
        {
            for (int d = 0; d < 4; d++)
            {
                var direction = (MazeDirection)d;
                if (!region.IsOpen(node, direction))
                {
                    continue;
                }

                Vector2Int next = MazeDirections.Step(node, direction);
                if (region.ContainsNode(next.x, next.y) && region.IsHideout(next.x, next.y))
                {
                    return true;
                }
            }

            return false;
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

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
