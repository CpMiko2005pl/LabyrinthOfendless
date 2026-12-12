using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using LabyrinthOfEndless.Maze.Lands;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// The Dead Forest: its regions repeat for a seed, its dead trees, fallen trunks and roots
    /// leave every corridor walkable (checked on a raster of the floor, from every gate to the
    /// other gates, to every corridor node and to every chamber door), it has no standing
    /// water, more places for enemies than the Overgrown Walls and leaf litter underfoot.
    /// </summary>
    public sealed class DeadForestTests
    {
        private static readonly int[] s_seeds = { 1977, 42 };

        // Half the width of a walker (the NavMesh agent radius, wider than the player), metres, and the raster.
        private const float WalkerRadius = 0.5f;
        private const float RasterCell = 0.25f;

        private readonly Dictionary<int, RegionBundle> _bundles = new Dictionary<int, RegionBundle>();

        [SetUp]
        public void NoOverride()
        {
            LandMap.HomeOverride = null;
        }

        private static Vector2Int ForestRegion(int seed)
        {
            for (int y = 2; y <= 3; y++)
            {
                for (int x = 1; x <= 12; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (LandMap.Of(seed, c) == LandKind.DeadForest)
                    {
                        return c;
                    }
                }
            }

            Assert.Fail($"no Dead Forest region in rows 2-3 of seed {seed}");
            return default;
        }

        private RegionBundle Get(int seed)
        {
            if (!_bundles.TryGetValue(seed, out RegionBundle bundle))
            {
                bundle = RegionBundle.Generate(seed, ForestRegion(seed), null);
                _bundles.Add(seed, bundle);
            }

            return bundle;
        }

        [Test]
        public void ARegion_IsTheSameForTheSameSeed()
        {
            RegionBundle bundle = Get(1977);
            Assert.That(bundle.Region.Land, Is.EqualTo(LandKind.DeadForest));
            RegionBundle again = RegionBundle.Generate(1977, bundle.Coordinates, null);
            Assert.That(again.Region.Checksum, Is.EqualTo(bundle.Region.Checksum));
            Assert.That(again.Dressing.Props.Count, Is.EqualTo(bundle.Dressing.Props.Count));
            Assert.That(again.Dressing.ComputeChecksum(), Is.EqualTo(bundle.Dressing.ComputeChecksum()));
            Assert.That(again.Landmarks.Count, Is.EqualTo(bundle.Landmarks.Count));
        }

        [Test]
        public void TheCorridors_HaveTreesTrunksLogsAndRoots([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionDressing plan = Get(seed).Dressing;
            var corridor = new Dictionary<PropKind, int>();
            foreach (PropPlacement prop in plan.Props)
            {
                if (prop.Chamber < 0)
                {
                    corridor.TryGetValue(prop.Kind, out int n);
                    corridor[prop.Kind] = n + 1;
                }
            }

            foreach (PropKind kind in new[] { PropKind.DeadAsh, PropKind.DeadAshTall, PropKind.FallenTrunk, PropKind.ThinLog, PropKind.RootsNarrow, PropKind.RootsWide, PropKind.RootsHigh, PropKind.RootsLow })
            {
                Assert.That(corridor.ContainsKey(kind) ? corridor[kind] : 0, Is.GreaterThan(5), $"{kind} in the corridors");
            }

            Assert.That(plan.Count(PropKind.RootsMass), Is.GreaterThan(0), "root masses in the chambers");
        }

        [Test]
        public void StandingTrees_KeepTheirCrownsOffTheWalls([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionBundle bundle = Get(seed);
            RegionData region = bundle.Region;
            int trees = 0;
            foreach (PropPlacement prop in bundle.Dressing.Props)
            {
                if (!PropCatalog.IsStandingTree(prop.Kind))
                {
                    continue;
                }

                trees++;
                PropCatalog.GetCrown(prop.Kind, out Vector2 min, out Vector2 max);

                // The crown's outline seen from above: its corners and the edges between them.
                var corners = new Vector3[4];
                for (int c = 0; c < 4; c++)
                {
                    var local = new Vector3(((c & 1) == 0 ? min.x : max.x) * prop.Scale.x, 0f, ((c & 2) == 0 ? min.y : max.y) * prop.Scale.z);
                    corners[c] = prop.Position + prop.Rotation * local;
                }

                int[] ring = { 0, 1, 3, 2 };
                for (int e = 0; e < 4; e++)
                {
                    Vector3 a = corners[ring[e]];
                    Vector3 b = corners[ring[(e + 1) & 3]];
                    for (int t = 0; t <= 8; t++)
                    {
                        Vector3 point = Vector3.Lerp(a, b, t / 8f);
                        Vector2Int tile = region.WorldToTile(point);
                        Assert.That(region.IsFloorTile(tile.x, tile.y), Is.True, $"{prop.Kind} at {prop.Position} reaches into a wall at {point}");
                        if (prop.Chamber >= 0)
                        {
                            Assert.That(region.GetChamberIndexAtTile(tile.x, tile.y), Is.EqualTo(prop.Chamber), $"{prop.Kind} at {prop.Position} reaches out of its chamber");
                        }
                    }
                }
            }

            Assert.That(trees, Is.GreaterThan(20), "standing trees in the region");
        }

        [Test]
        public void EveryOtherStraightCorridor_HasAStandingTree([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionBundle bundle = Get(seed);
            RegionData region = bundle.Region;

            // Straight runs of at least two corridor nodes, each a list of node centres.
            var runs = new List<List<Vector3>>();
            CollectRuns(region, 0, runs);
            CollectRuns(region, 1, runs);

            int withTree = 0;
            foreach (List<Vector3> run in runs)
            {
                bool found = false;
                foreach (PropPlacement prop in bundle.Dressing.Props)
                {
                    if (prop.Chamber >= 0 || !PropCatalog.IsStandingTree(prop.Kind))
                    {
                        continue;
                    }

                    foreach (Vector3 centre in run)
                    {
                        if (Vector2.Distance(new Vector2(prop.Position.x, prop.Position.z), new Vector2(centre.x, centre.z)) < 3f)
                        {
                            found = true;
                            break;
                        }
                    }

                    if (found)
                    {
                        break;
                    }
                }

                withTree += found ? 1 : 0;
            }

            Assert.That(runs.Count, Is.GreaterThan(10), "straight corridors");
            Assert.That(withTree / (float)runs.Count, Is.GreaterThanOrEqualTo(0.5f), $"{withTree} of {runs.Count} straight corridors have a standing tree");
        }

        // Straight runs of at least two corridor nodes along one axis (0: x, 1: y), as node centres.
        private static void CollectRuns(RegionData region, int axis, List<List<Vector3>> runs)
        {
            int lines = axis == 0 ? region.NodesY : region.NodesX;
            int length = axis == 0 ? region.NodesX : region.NodesY;
            for (int line = 0; line < lines; line++)
            {
                List<Vector3> run = null;
                for (int step = 0; step <= length; step++)
                {
                    int x = axis == 0 ? step : line;
                    int y = axis == 0 ? line : step;
                    if (step < length && Straight(region, x, y, axis))
                    {
                        run ??= new List<Vector3>();
                        run.Add(region.GetNodeCenter(new Vector2Int(x, y)));
                        continue;
                    }

                    if (run != null && run.Count >= 2)
                    {
                        runs.Add(run);
                    }

                    run = null;
                }
            }
        }

        // A corridor node open on both sides along the axis (0: x, 1: y) and closed across it.
        private static bool Straight(RegionData region, int x, int y, int axis)
        {
            if (region.GetChamberIndex(x, y) >= 0 || region.IsHideout(x, y))
            {
                return false;
            }

            bool north = region.IsOpen(x, y, MazeDirection.North);
            bool east = region.IsOpen(x, y, MazeDirection.East);
            bool south = region.IsOpen(x, y, MazeDirection.South);
            bool west = region.IsOpen(x, y, MazeDirection.West);
            return axis == 0 ? east && west && !north && !south : north && south && !east && !west;
        }

        [Test]
        public void EveryCorridor_StaysWalkable([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionBundle bundle = Get(seed);
            RegionData region = bundle.Region;
            int width = Mathf.CeilToInt(region.SizeX / RasterCell);
            int depth = Mathf.CeilToInt(region.SizeZ / RasterCell);
            var free = new bool[width * depth];

            // The floor, kept a walker's half width from the walls.
            for (int j = 0; j < depth; j++)
            {
                for (int i = 0; i < width; i++)
                {
                    var p = new Vector2((i + 0.5f) * RasterCell, (j + 0.5f) * RasterCell);
                    free[i + j * width] = Floor(region, p) && Floor(region, p + new Vector2(WalkerRadius, 0f)) && Floor(region, p - new Vector2(WalkerRadius, 0f))
                        && Floor(region, p + new Vector2(0f, WalkerRadius)) && Floor(region, p - new Vector2(0f, WalkerRadius))
                        && Floor(region, p + new Vector2(0.7f, 0.7f) * WalkerRadius) && Floor(region, p + new Vector2(-0.7f, 0.7f) * WalkerRadius)
                        && Floor(region, p + new Vector2(0.7f, -0.7f) * WalkerRadius) && Floor(region, p + new Vector2(-0.7f, -0.7f) * WalkerRadius);
                }
            }

            // Every solid prop and great tree, grown by the same half width.
            foreach (PropPlacement prop in bundle.Dressing.Props)
            {
                if (prop.Solid)
                {
                    Block(free, width, depth, prop.Footprint.Center, prop.Footprint.BoundingRadius + WalkerRadius, p => prop.Footprint.DistanceTo(p) < WalkerRadius);
                }
            }

            foreach (Landmark landmark in bundle.Landmarks)
            {
                if (landmark.Kind == LandmarkKind.GreatTree)
                {
                    var centre = new Vector2(landmark.Position.x, landmark.Position.z);
                    float reach = landmark.Width * 0.5f + WalkerRadius;
                    Block(free, width, depth, centre, reach, p => (p - centre).sqrMagnitude < reach * reach);
                }
            }

            // From the south gate to everything that must be reached.
            bool[] reached = Flood(free, width, depth, region, region.GetGateNode(MazeDirection.South));
            var failures = new List<string>();
            for (int side = 0; side < 4; side++)
            {
                Vector2Int gate = region.GetGateNode((MazeDirection)side);
                if (!AnyReached(reached, width, region, gate))
                {
                    failures.Add($"gate {(MazeDirection)side} at {gate}");
                }
            }

            for (int y = 0; y < region.NodesY; y++)
            {
                for (int x = 0; x < region.NodesX; x++)
                {
                    if (region.GetChamberIndex(x, y) < 0 && !region.IsHideout(x, y) && !AnyReached(reached, width, region, new Vector2Int(x, y)))
                    {
                        failures.Add($"corridor node ({x}, {y})");
                    }
                }
            }

            foreach (Chamber chamber in region.Chambers)
            {
                foreach (MazeDoor door in chamber.Doors)
                {
                    if (!AnyReached(reached, width, region, door.InsideNode))
                    {
                        failures.Add($"door of chamber {chamber.Index} at {door.InsideNode}");
                    }
                }
            }

            Assert.That(failures, Is.Empty, $"cut off in region {region.Coordinates} of seed {seed}: " + string.Join(", ", failures.GetRange(0, Mathf.Min(10, failures.Count))));
        }

        [Test]
        public void TheForest_HasNoStandingWater()
        {
            Assert.That(LandProfiles.Of(LandKind.DeadForest).HasStandingWater, Is.False);
            foreach (int seed in s_seeds)
            {
                RegionData region = Get(seed).Region;
                RegionWater water = region.Water ?? RegionWater.Plan(region);
                Assert.That(water == null || water.FloodedNodeCount == 0, $"flooded nodes in {region.Coordinates} of seed {seed}");
            }
        }

        [Test]
        public void TheForest_HasMoreEnemySpots_ThanTheOvergrownWalls([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData forest = Get(seed).Region;
            var overgrownCoordinates = new Vector2Int(forest.Coordinates.x, 0);
            Assert.That(LandMap.Of(seed, overgrownCoordinates), Is.EqualTo(LandKind.OvergrownWalls));
            RegionData overgrown = RegionGenerator.Generate(seed, overgrownCoordinates);
            Assert.That(forest.EnemySpawnNodes.Count, Is.GreaterThan(overgrown.EnemySpawnNodes.Count));
        }

        [Test]
        public void UnderfootInTheForest_IsLeafLitter()
        {
            Assert.That(LandProfiles.Of(LandKind.DeadForest).Underfoot, Is.EqualTo(GroundCover.LeafLitter));
            Assert.That(LandProfiles.Of(LandKind.OvergrownWalls).Underfoot, Is.EqualTo(GroundCover.Paving));

            System.Func<Vector3, GroundCover> source = p => p.x > 0f ? GroundCover.LeafLitter : GroundCover.Paving;
            WorldGround.SetSource(source);
            try
            {
                Assert.That(WorldGround.CoverAt(new Vector3(5f, 0f, 0f)), Is.EqualTo(GroundCover.LeafLitter));
                Assert.That(WorldGround.IsLeafLitter(new Vector3(5f, 0f, 0f)), Is.True);
                Assert.That(WorldGround.CoverAt(new Vector3(-5f, 0f, 0f)), Is.EqualTo(GroundCover.Paving));
            }
            finally
            {
                WorldGround.ClearSource(source);
            }

            Assert.That(WorldGround.CoverAt(new Vector3(5f, 0f, 0f)), Is.EqualTo(GroundCover.Paving), "no world, no litter");
        }

        private static bool Floor(RegionData region, Vector2 p)
        {
            int tx = MazeMetrics.WorldToTile(p.x);
            int ty = MazeMetrics.WorldToTile(p.y);
            return region.ContainsTile(tx, ty) && region.IsFloorTile(tx, ty) && !region.IsHideoutRoomTile(tx, ty);
        }

        private static void Block(bool[] free, int width, int depth, Vector2 centre, float reach, System.Func<Vector2, bool> inside)
        {
            int i0 = Mathf.Max(0, Mathf.FloorToInt((centre.x - reach) / RasterCell));
            int i1 = Mathf.Min(width - 1, Mathf.CeilToInt((centre.x + reach) / RasterCell));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((centre.y - reach) / RasterCell));
            int j1 = Mathf.Min(depth - 1, Mathf.CeilToInt((centre.y + reach) / RasterCell));
            for (int j = j0; j <= j1; j++)
            {
                for (int i = i0; i <= i1; i++)
                {
                    if (free[i + j * width] && inside(new Vector2((i + 0.5f) * RasterCell, (j + 0.5f) * RasterCell)))
                    {
                        free[i + j * width] = false;
                    }
                }
            }
        }

        private static bool[] Flood(bool[] free, int width, int depth, RegionData region, Vector2Int start)
        {
            var reached = new bool[free.Length];
            var queue = new Queue<int>();
            foreach (int cell in CellsOf(region, width, start))
            {
                if (free[cell] && !reached[cell])
                {
                    reached[cell] = true;
                    queue.Enqueue(cell);
                }
            }

            Assert.That(queue.Count, Is.GreaterThan(0), "the south gate node has no free ground");
            while (queue.Count > 0)
            {
                int cell = queue.Dequeue();
                int i = cell % width;
                int j = cell / width;
                for (int k = 0; k < 4; k++)
                {
                    int ni = i + (k == 0 ? 1 : k == 1 ? -1 : 0);
                    int nj = j + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (ni < 0 || nj < 0 || ni >= width || nj >= depth)
                    {
                        continue;
                    }

                    int next = ni + nj * width;
                    if (free[next] && !reached[next])
                    {
                        reached[next] = true;
                        queue.Enqueue(next);
                    }
                }
            }

            return reached;
        }

        private static bool AnyReached(bool[] reached, int width, RegionData region, Vector2Int node)
        {
            foreach (int cell in CellsOf(region, width, node))
            {
                if (reached[cell])
                {
                    return true;
                }
            }

            return false;
        }

        // The raster cells inside a node's 4 m cell.
        private static IEnumerable<int> CellsOf(RegionData region, int width, Vector2Int node)
        {
            Vector3 centre = region.GetNodeCenter(node);
            float half = MazeMetrics.CellSize * 0.5f;
            int i0 = Mathf.FloorToInt((centre.x - half) / RasterCell);
            int i1 = Mathf.FloorToInt((centre.x + half) / RasterCell) - 1;
            int j0 = Mathf.FloorToInt((centre.z - half) / RasterCell);
            int j1 = Mathf.FloorToInt((centre.z + half) / RasterCell) - 1;
            for (int j = j0; j <= j1; j++)
            {
                for (int i = i0; i <= i1; i++)
                {
                    yield return i + j * width;
                }
            }
        }
    }
}
