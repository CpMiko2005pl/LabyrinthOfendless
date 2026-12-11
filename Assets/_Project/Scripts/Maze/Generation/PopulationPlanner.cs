using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Step 5 of generation: decides where things may live, from what the layout looks like.
    /// Enemies get dead ends and chambers that are a fair walk from the start and far from
    /// each other; loot goes into dead ends.
    /// </summary>
    internal static class PopulationPlanner
    {
        private const float ChamberWeight = 1.2f;
        private const float DeadEndWeight = 1f;
        private const float CorridorWeight = 0.4f;
        private const float CornerCuttingFactor = 1.4143f;
        private const int LootSalt = 0x4C4F4F54;
        private const int JitterSalt = 0x454E454D;

        public static void Plan(RegionDraft draft)
        {
            PlanEnemies(draft);
            PlanLoot(draft);
        }

        private static void PlanEnemies(RegionDraft draft)
        {
            RegionSettings settings = draft.Settings;
            draft.EnemySpawnNodes.Clear();
            if (settings.EnemySpawnCount <= 0)
            {
                return;
            }

            int width = draft.NodesX;

            // Steps along the node graph overestimate the real walk, which cuts corners: a
            // staircase of steps is a diagonal on foot. The factor keeps the real walk above
            // the minimum as well.
            int minSteps = Mathf.CeilToInt(settings.MinEnemyPathDistance * CornerCuttingFactor / MazeMetrics.NodePitch);

            // Candidates: every corridor node far enough, plus the middle node of each chamber.
            var nodes = new List<int>(draft.NodeCount);
            var weights = new List<float>(draft.NodeCount);
            for (int i = 0; i < draft.NodeCount; i++)
            {
                if (draft.PathSteps[i] < minSteps)
                {
                    continue;
                }

                int chamberIndex = draft.ChamberIndex[i];
                if (chamberIndex >= 0)
                {
                    Chamber chamber = draft.Chambers[chamberIndex];
                    Vector2Int center = chamber.CenterNode;
                    if (chamber.Kind == ChamberKind.Start || draft.NodeIndex(center.x, center.y) != i)
                    {
                        continue;
                    }

                    nodes.Add(i);
                    weights.Add(ChamberWeight);
                }
                else
                {
                    nodes.Add(i);
                    weights.Add(draft.DeadEnd[i] ? DeadEndWeight : CorridorWeight);
                }
            }

            if (nodes.Count == 0)
            {
                return;
            }

            int jitterSeed = MazeHash.Combine(draft.Seed, JitterSalt);
            var nearest = new float[nodes.Count];
            var taken = new bool[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                nearest[i] = NodeDistance(nodes[i], draft.NodeIndex(draft.StartNode.x, draft.StartNode.y), width);
            }

            var chosen = new List<int>(settings.EnemySpawnCount);

            // The first one is the closest good hiding place, so the first encounter comes early.
            int first = -1;
            for (int i = 0; i < nodes.Count; i++)
            {
                if (weights[i] < DeadEndWeight)
                {
                    continue;
                }

                if (first < 0 || draft.PathSteps[nodes[i]] < draft.PathSteps[nodes[first]])
                {
                    first = i;
                }
            }

            if (first >= 0)
            {
                Take(first, nodes, nearest, taken, chosen, width);
            }

            // The rest spread out: always the candidate farthest from everything chosen so far.
            while (chosen.Count < settings.EnemySpawnCount)
            {
                int best = -1;
                float bestScore = -1f;
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (taken[i])
                    {
                        continue;
                    }

                    int node = nodes[i];
                    float jitter = MazeHash.Value01(jitterSeed, node % width, node / width) * 0.5f;
                    float score = (nearest[i] + jitter) * weights[i];
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = i;
                    }
                }

                if (best < 0)
                {
                    break;
                }

                Take(best, nodes, nearest, taken, chosen, width);
            }

            SortByPathSteps(chosen, draft.PathSteps);
            for (int i = 0; i < chosen.Count; i++)
            {
                draft.EnemySpawnNodes.Add(new Vector2Int(chosen[i] % width, chosen[i] / width));
            }
        }

        private static void Take(int index, List<int> nodes, float[] nearest, bool[] taken, List<int> chosen, int width)
        {
            taken[index] = true;
            int node = nodes[index];
            chosen.Add(node);
            for (int i = 0; i < nodes.Count; i++)
            {
                float distance = NodeDistance(nodes[i], node, width);
                if (distance < nearest[i])
                {
                    nearest[i] = distance;
                }
            }
        }

        private static float NodeDistance(int a, int b, int width)
        {
            float dx = a % width - b % width;
            float dy = a / width - b / width;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static void SortByPathSteps(List<int> nodes, int[] pathSteps)
        {
            for (int i = 1; i < nodes.Count; i++)
            {
                int item = nodes[i];
                int j = i - 1;
                while (j >= 0 && (pathSteps[nodes[j]] > pathSteps[item] || (pathSteps[nodes[j]] == pathSteps[item] && nodes[j] > item)))
                {
                    nodes[j + 1] = nodes[j];
                    j--;
                }

                nodes[j + 1] = item;
            }
        }

        private static void PlanLoot(RegionDraft draft)
        {
            draft.LootNodes.Clear();
            int lootSeed = MazeHash.Combine(draft.Seed, LootSalt);
            for (int i = 0; i < draft.DeadEnds.Count; i++)
            {
                Vector2Int node = draft.DeadEnds[i];
                if (draft.EnemySpawnNodes.Contains(node))
                {
                    continue;
                }

                if (MazeHash.Value01(lootSeed, node.x, node.y) < draft.Settings.LootDeadEndRatio)
                {
                    draft.LootNodes.Add(node);
                }
            }
        }
    }
}
