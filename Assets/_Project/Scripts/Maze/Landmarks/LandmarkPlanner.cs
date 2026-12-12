using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Landmarks
{
    /// <summary>
    /// Chooses the landmarks of a region: a few towers on junctions of walls and a few great
    /// dead trees in dead ends, spread out so that each stretch of the region has its own.
    /// The choice depends only on the region, so it is the same every time the region is
    /// generated and different for every region. Pure arithmetic; safe on any thread.
    /// </summary>
    public static class LandmarkPlanner
    {
        public const int MinTowers = 3;
        public const int MaxTowers = 4;
        public const int MinTrees = 2;
        public const int MaxTrees = 3;

        /// <summary>Landmarks keep at least this far from each other, metres.</summary>
        public const float Spacing = 70f;

        /// <summary>Towers rise this far above the wall they stand on, metres.</summary>
        public const float MinTowerRise = 16f;
        public const float MaxTowerRise = 28f;

        public const float MinTreeHeight = 20f;
        public const float MaxTreeHeight = 28f;

        private const int Salt = 0x4C4D524B;
        private const int Attempts = 400;

        // Nodes a landmark keeps from the boundary walls, which are landmarks enough themselves.
        private const int EdgeNodes = 5;

        public static List<Landmark> Plan(RegionData region)
        {
            var landmarks = new List<Landmark>(MaxTowers + MaxTrees);
            var rng = new MazeRandom(MazeHash.Combine(region.Seed, Salt), 0);
            int edge = Mathf.Min(EdgeNodes, Mathf.Min(region.NodesX, region.NodesY) / 4);

            PlaceTowers(region, ref rng, edge, landmarks);
            PlaceTrees(region, ref rng, edge, landmarks);
            return landmarks;
        }

        // A tower stands on a pillar tile: the 2 x 2 m of wall where wall strips cross.
        private static void PlaceTowers(RegionData region, ref MazeRandom rng, int edge, List<Landmark> landmarks)
        {
            int wanted = rng.Range(MinTowers, MaxTowers + 1);
            int minNodeX = edge;
            int maxNodeX = region.NodesX - edge;
            int minNodeY = edge;
            int maxNodeY = region.NodesY - edge;
            if (maxNodeX <= minNodeX || maxNodeY <= minNodeY)
            {
                return;
            }

            float spacing = Spacing;
            int placed = 0;
            for (int attempt = 0; attempt < Attempts && placed < wanted; attempt++)
            {
                // Halfway through, settle for landmarks that stand closer together.
                if (attempt == Attempts / 2)
                {
                    spacing *= 0.5f;
                }

                // The pillar at the south-west corner of a node.
                int tx = rng.Range(minNodeX, maxNodeX + 1) * 2;
                int ty = rng.Range(minNodeY, maxNodeY + 1) * 2;
                if (region.IsFloorTile(tx, ty))
                {
                    continue;
                }

                Vector3 position = region.GetTileCenter(tx, ty);
                if (!IsClear(landmarks, position, spacing))
                {
                    continue;
                }

                float baseHeight = region.GetWallHeight(tx, ty);
                LandmarkKind kind = rng.Chance(0.4f) ? LandmarkKind.BrokenTower : LandmarkKind.Tower;
                float rise = Mathf.Lerp(MinTowerRise, MaxTowerRise, rng.NextFloat());
                float width = Mathf.Lerp(3.0f, 3.6f, rng.NextFloat());
                landmarks.Add(new Landmark(kind, position, baseHeight, baseHeight + rise, width, rng.NextUInt()));
                placed++;
            }
        }

        // A great tree fills a dead end that holds no loot.
        private static void PlaceTrees(RegionData region, ref MazeRandom rng, int edge, List<Landmark> landmarks)
        {
            // A forest land has more of them, closer together, and keeps them out of the dead
            // ends that are hideouts or where enemies start.
            float scale = Lands.LandProfiles.Of(region.Land).GreatTreeScale;
            bool forest = scale > 1f;
            var candidates = new List<Vector2Int>();
            var loot = new HashSet<Vector2Int>(region.LootNodes);
            foreach (Vector2Int node in region.DeadEnds)
            {
                bool inside = node.x >= edge && node.y >= edge && node.x < region.NodesX - edge && node.y < region.NodesY - edge;
                bool kept = forest && (region.IsHideout(node.x, node.y) || ContainsNode(region.EnemySpawnNodes, node));
                if (inside && !kept && !loot.Contains(node) && region.GetChamberIndex(node.x, node.y) < 0)
                {
                    candidates.Add(node);
                }
            }

            int wanted = Mathf.RoundToInt(rng.Range(MinTrees, MaxTrees + 1) * scale);
            float spacing = forest ? Spacing * 0.65f : Spacing;
            int placed = 0;
            for (int attempt = 0; attempt < Attempts && placed < wanted && candidates.Count > 0; attempt++)
            {
                if (attempt == Attempts / 2)
                {
                    spacing *= 0.5f;
                }

                int pick = rng.Range(0, candidates.Count);
                Vector3 position = region.GetNodeCenter(candidates[pick]);
                if (!IsClear(landmarks, position, spacing))
                {
                    continue;
                }

                candidates.RemoveAt(pick);
                float height = Mathf.Lerp(MinTreeHeight, MaxTreeHeight, rng.NextFloat());
                float width = DeadTreeMeshBuilder.TrunkRadius(height) * 2f;
                landmarks.Add(new Landmark(LandmarkKind.GreatTree, position, 0f, height, width, rng.NextUInt()));
                placed++;
            }
        }

        private static bool ContainsNode(IReadOnlyList<Vector2Int> nodes, Vector2Int node)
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

        private static bool IsClear(List<Landmark> landmarks, Vector3 position, float spacing)
        {
            for (int i = 0; i < landmarks.Count; i++)
            {
                if ((landmarks[i].Position - position).sqrMagnitude < spacing * spacing)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
