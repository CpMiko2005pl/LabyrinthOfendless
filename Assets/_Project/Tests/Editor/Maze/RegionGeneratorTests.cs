using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>Checks the promises the region generator makes to the rest of the game.</summary>
    public sealed class RegionGeneratorTests
    {
        private static readonly int[] s_seeds = { 0, 1, 2, 7, 42, 1977, 20261211, -5, int.MaxValue, int.MinValue };

        private static readonly Dictionary<int, RegionData> s_regions = new Dictionary<int, RegionData>();

        private static RegionData Region(int seed)
        {
            if (!s_regions.TryGetValue(seed, out RegionData region))
            {
                region = RegionGenerator.Generate(seed);
                s_regions.Add(seed, region);
            }

            return region;
        }

        [Test]
        public void SameSeed_GivesIdenticalRegion([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData first = RegionGenerator.Generate(seed);
            RegionData second = RegionGenerator.Generate(seed);

            Assert.That(second.Checksum, Is.EqualTo(first.Checksum));
            Assert.That(first.ContentEquals(second), Is.True);

            // Compare through the public surface as well, independently of ContentEquals.
            for (int y = 0; y < first.TilesY; y++)
            {
                for (int x = 0; x < first.TilesX; x++)
                {
                    Assert.That(second.IsFloorTile(x, y), Is.EqualTo(first.IsFloorTile(x, y)));
                    Assert.That(second.GetWallHeight(x, y), Is.EqualTo(first.GetWallHeight(x, y)));
                    Assert.That(second.GetSkyOpenness(x, y), Is.EqualTo(first.GetSkyOpenness(x, y)));
                }
            }

            Assert.That(second.EnemySpawnNodes, Is.EqualTo(first.EnemySpawnNodes));
            Assert.That(second.MainRoute, Is.EqualTo(first.MainRoute));
        }

        [Test]
        public void DifferentSeeds_GiveDifferentRegions()
        {
            for (int i = 1; i < s_seeds.Length; i++)
            {
                RegionData a = Region(s_seeds[i - 1]);
                RegionData b = Region(s_seeds[i]);
                Assert.That(a.Checksum, Is.Not.EqualTo(b.Checksum), $"seeds {s_seeds[i - 1]} and {s_seeds[i]}");
                Assert.That(a.ContentEquals(b), Is.False);
            }
        }

        [Test]
        public void Generation_GivesTheSameResultOffTheMainThread()
        {
            RegionData onMainThread = RegionGenerator.Generate(31337);
            RegionData onWorker = Task.Run(() => RegionGenerator.Generate(31337)).GetAwaiter().GetResult();
            Assert.That(onMainThread.ContentEquals(onWorker), Is.True);
        }

        [Test]
        public void EveryFloorTile_IsReachableFromTheStart([ValueSource(nameof(s_seeds))] int seed)
        {
            AssertFullyReachable(Region(seed));
        }

        [Test]
        public void EveryNode_IsFloorWithAPathFromTheStart([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = Region(seed);
            Assert.That(region.GetPathSteps(region.StartNode.x, region.StartNode.y), Is.Zero);

            for (int y = 0; y < region.NodesY; y++)
            {
                for (int x = 0; x < region.NodesX; x++)
                {
                    Assert.That(region.IsFloorTile(MazeMetrics.NodeToTile(x), MazeMetrics.NodeToTile(y)), Is.True);
                    Assert.That(region.GetPathSteps(x, y), Is.GreaterThanOrEqualTo(0), $"node {x},{y}");

                    // Both sides of an edge agree, and an open edge is a floor slab.
                    foreach (MazeDirection direction in new[] { MazeDirection.North, MazeDirection.East })
                    {
                        int nx = x + MazeDirections.Dx(direction);
                        int ny = y + MazeDirections.Dy(direction);
                        bool open = region.IsOpen(x, y, direction);
                        Assert.That(region.IsOpen(nx, ny, MazeDirections.Opposite(direction)), Is.EqualTo(open));
                        int slabX = MazeMetrics.NodeToTile(x) + MazeDirections.Dx(direction);
                        int slabY = MazeMetrics.NodeToTile(y) + MazeDirections.Dy(direction);
                        // A gateway is a floor slab too, though it leads out of the region.
                        Assert.That(region.IsFloorTile(slabX, slabY), Is.EqualTo(open || region.IsGateTile(slabX, slabY)));
                    }
                }
            }
        }

        [Test]
        public void OuterBoundary_IsClosedExceptForItsFourGates([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = Region(seed);
            int gates = 0;
            for (int y = 0; y < region.TilesY; y++)
            {
                for (int x = 0; x < region.TilesX; x++)
                {
                    if (!region.IsBoundaryTile(x, y))
                    {
                        continue;
                    }

                    bool gate = region.IsGateTile(x, y);
                    gates += gate ? 1 : 0;
                    Assert.That(region.IsWallTile(x, y), Is.EqualTo(!gate), $"boundary tile {x},{y}");
                }
            }

            Assert.That(gates, Is.EqualTo(4), "one gateway in each wall");

            // The node graph never leaves the region: a gate is not an open edge.
            for (int x = 0; x < region.NodesX; x++)
            {
                Assert.That(region.IsOpen(x, 0, MazeDirection.South), Is.False);
                Assert.That(region.IsOpen(x, region.NodesY - 1, MazeDirection.North), Is.False);
            }

            for (int y = 0; y < region.NodesY; y++)
            {
                Assert.That(region.IsOpen(0, y, MazeDirection.West), Is.False);
                Assert.That(region.IsOpen(region.NodesX - 1, y, MazeDirection.East), Is.False);
            }

            // The way on is the gate in the north wall.
            Assert.That(region.GateNode.y, Is.EqualTo(region.NodesY - 1));
            Assert.That(region.GateNode, Is.EqualTo(region.GetGateNode(MazeDirection.North)));
            Assert.That(region.GateTile, Is.EqualTo(new Vector2Int(MazeMetrics.NodeToTile(region.GateNode.x), region.TilesY - 1)));
            Assert.That(region.IsFloorTile(region.GateTile.x, region.GateTile.y), Is.True);

            for (int side = 0; side < MazeDirections.Count; side++)
            {
                Vector2Int node = region.GetGateNode((MazeDirection)side);
                Assert.That(region.GetChamberIndex(node.x, node.y), Is.EqualTo(-1), "a gate opens into a corridor");
                Assert.That(region.IsDeadEnd(node.x, node.y), Is.False, "the node at a gate has the gate as a way out");
            }
        }

        [Test]
        public void Chambers_AreInsideBoundsAndApart([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = Region(seed);
            RegionSettings settings = region.Settings;
            int ordinary = 0;
            int starts = 0;
            int largestSide = 0;

            for (int i = 0; i < region.Chambers.Count; i++)
            {
                Chamber a = region.Chambers[i];
                Assert.That(a.Index, Is.EqualTo(i));
                Assert.That(a.X, Is.GreaterThanOrEqualTo(0));
                Assert.That(a.Y, Is.GreaterThanOrEqualTo(0));
                Assert.That(a.XMax, Is.LessThanOrEqualTo(region.NodesX));
                Assert.That(a.YMax, Is.LessThanOrEqualTo(region.NodesY));
                largestSide = Mathf.Max(largestSide, Mathf.Max(a.Width, a.Height));

                if (a.Kind == ChamberKind.Start)
                {
                    starts++;
                    Assert.That(a.Y, Is.Zero, "the start chamber sits on the south edge");
                    Assert.That(new Vector2Int(a.Width, a.Height), Is.EqualTo(new Vector2Int(2, 2)));
                    Assert.That(Mathf.Abs(a.X + 1 - region.NodesX / 2), Is.LessThanOrEqualTo(region.NodesX / 4));
                }
                else
                {
                    ordinary++;
                    Assert.That(a.Width, Is.GreaterThanOrEqualTo(settings.MinChamberSize));
                    Assert.That(a.Height, Is.GreaterThanOrEqualTo(settings.MinChamberSize));
                    Assert.That(a.Width, Is.LessThanOrEqualTo(settings.GreatCourtyardMaxSize));
                    Assert.That(a.Height, Is.LessThanOrEqualTo(settings.GreatCourtyardMaxSize));
                }

                for (int j = i + 1; j < region.Chambers.Count; j++)
                {
                    Chamber b = region.Chambers[j];

                    // At least one free node between any two chambers, diagonals included.
                    bool apart = a.XMax < b.X || b.XMax < a.X || a.YMax < b.Y || b.YMax < a.Y;
                    Assert.That(apart, Is.True, $"chambers {i} and {j} touch or overlap");
                }

                for (int y = a.Y; y < a.YMax; y++)
                {
                    for (int x = a.X; x < a.XMax; x++)
                    {
                        Assert.That(region.GetChamberIndex(x, y), Is.EqualTo(i));
                    }
                }
            }

            Assert.That(starts, Is.EqualTo(1));
            Assert.That(region.StartChamber, Is.Not.Null);
            Assert.That(region.StartChamber.Contains(region.StartNode), Is.True);
            Assert.That(ordinary, Is.GreaterThanOrEqualTo(settings.MinChambers));
            Assert.That(ordinary, Is.LessThanOrEqualTo(settings.MaxChambers + 1));
            Assert.That(largestSide, Is.GreaterThanOrEqualTo(settings.GreatCourtyardMinSize), "there is a great courtyard");
        }

        [Test]
        public void Chambers_AreOpenInsideAndHaveOneToFourDoors([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = Region(seed);
            foreach (Chamber chamber in region.Chambers)
            {
                int openings = 0;
                for (int y = chamber.Y; y < chamber.YMax; y++)
                {
                    for (int x = chamber.X; x < chamber.XMax; x++)
                    {
                        for (int d = 0; d < MazeDirections.Count; d++)
                        {
                            var direction = (MazeDirection)d;
                            bool inside = chamber.Contains(x + MazeDirections.Dx(direction), y + MazeDirections.Dy(direction));
                            if (inside)
                            {
                                Assert.That(region.IsOpen(x, y, direction), Is.True, $"interior wall in chamber {chamber.Index}");
                            }
                            else if (region.IsOpen(x, y, direction))
                            {
                                openings++;
                            }
                        }
                    }
                }

                // Every tile inside the chamber is floor, pillars included.
                int tileMinX = MazeMetrics.NodeToTile(chamber.X);
                int tileMaxX = MazeMetrics.NodeToTile(chamber.XMax - 1);
                int tileMinY = MazeMetrics.NodeToTile(chamber.Y);
                int tileMaxY = MazeMetrics.NodeToTile(chamber.YMax - 1);
                for (int ty = tileMinY; ty <= tileMaxY; ty++)
                {
                    for (int tx = tileMinX; tx <= tileMaxX; tx++)
                    {
                        Assert.That(region.IsFloorTile(tx, ty), Is.True, $"tile {tx},{ty} in chamber {chamber.Index}");
                        Assert.That(region.GetChamberIndexAtTile(tx, ty), Is.EqualTo(chamber.Index));
                    }
                }

                Assert.That(chamber.Doors.Count, Is.EqualTo(openings));
                Assert.That(chamber.Doors.Count, Is.InRange(1, 4), $"doors of chamber {chamber.Index}");
                foreach (MazeDoor door in chamber.Doors)
                {
                    Assert.That(chamber.Contains(door.InsideNode), Is.True);
                    Assert.That(region.GetChamberIndex(door.OutsideNode.x, door.OutsideNode.y), Is.EqualTo(-1));
                    Assert.That(region.IsFloorTile(door.Tile.x, door.Tile.y), Is.True);
                }
            }

            Assert.That(region.StartChamber.Doors.Count, Is.EqualTo(1), "the start chamber has a single exit");
            Assert.That(region.StartChamber.Doors[0].Direction, Is.EqualTo(region.StartFacing));
        }

        [Test]
        public void EnemySpawns_AreFarEnoughFromTheStart([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = Region(seed);
            Assert.That(region.EnemySpawnNodes.Count, Is.GreaterThanOrEqualTo(12));

            var seen = new HashSet<Vector2Int>();
            float previous = 0f;
            foreach (Vector2Int node in region.EnemySpawnNodes)
            {
                float distance = region.GetPathDistance(node);
                Assert.That(distance, Is.GreaterThanOrEqualTo(region.Settings.MinEnemyPathDistance), $"spawn {node}");
                Assert.That(distance, Is.GreaterThanOrEqualTo(60f));
                Assert.That(distance, Is.GreaterThanOrEqualTo(previous), "spawns are ordered nearest first");
                Assert.That(seen.Add(node), Is.True, $"spawn {node} is listed twice");
                previous = distance;
            }
        }

        [Test]
        public void Loops_LowerTheDeadEndCount([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = Region(seed);
            Assert.That(region.DeadEnds.Count, Is.LessThan(region.DeadEndCountBeforeLoops));

            float removed = 1f - (float)region.DeadEnds.Count / region.DeadEndCountBeforeLoops;
            Assert.That(removed, Is.InRange(0.3f, 0.4f), "about 35% of the dead ends become loops");

            foreach (Vector2Int node in region.DeadEnds)
            {
                Assert.That(region.GetOpenCount(node.x, node.y), Is.EqualTo(1));
                Assert.That(region.GetChamberIndex(node.x, node.y), Is.EqualTo(-1));
                Assert.That(region.IsDeadEnd(node.x, node.y), Is.True);
            }

            foreach (Vector2Int node in region.LootNodes)
            {
                Assert.That(region.IsDeadEnd(node.x, node.y), Is.True, "loot lies in dead ends");
            }
        }

        [Test]
        public void WithoutLoops_EveryDeadEndStays()
        {
            var settings = new RegionSettings { DeadEndRemovalRatio = 0f };
            RegionData region = RegionGenerator.Generate(1977, settings);
            Assert.That(region.DeadEnds.Count, Is.EqualTo(region.DeadEndCountBeforeLoops));
            Assert.That(region.DeadEnds.Count, Is.GreaterThan(Region(1977).DeadEnds.Count));
            AssertFullyReachable(region);
        }

        [Test]
        public void MainRoute_LeadsFromTheStartToTheGate([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = Region(seed);
            IReadOnlyList<Vector2Int> route = region.MainRoute;
            Assert.That(route.Count, Is.GreaterThan(region.NodesY));
            Assert.That(route[0], Is.EqualTo(region.StartNode));
            Assert.That(route[route.Count - 1], Is.EqualTo(region.GateNode));
            Assert.That(region.GetPathSteps(region.GateNode.x, region.GateNode.y), Is.EqualTo(route.Count - 1));

            for (int i = 1; i < route.Count; i++)
            {
                Vector2Int step = route[i] - route[i - 1];
                Assert.That(Mathf.Abs(step.x) + Mathf.Abs(step.y), Is.EqualTo(1));
                MazeDirection direction = step.x > 0 ? MazeDirection.East : step.x < 0 ? MazeDirection.West : step.y > 0 ? MazeDirection.North : MazeDirection.South;
                Assert.That(region.IsOpen(route[i - 1], direction), Is.True);
                Assert.That(region.IsOnMainRoute(route[i].x, route[i].y), Is.True);
            }
        }

        [Test]
        public void Walls_FollowTheHeightRules([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = Region(seed);
            RegionSettings settings = region.Settings;
            double chamberSum = 0d;
            double corridorSum = 0d;
            int chamberTiles = 0;
            int corridorTiles = 0;

            for (int y = 0; y < region.TilesY; y++)
            {
                for (int x = 0; x < region.TilesX; x++)
                {
                    float height = region.GetWallHeight(x, y);
                    float openness = region.GetSkyOpenness(x, y);
                    Assert.That(openness, Is.InRange(0f, 1f));

                    if (region.IsFloorTile(x, y))
                    {
                        Assert.That(height, Is.Zero);
                        if (region.GetChamberIndexAtTile(x, y) >= 0)
                        {
                            chamberSum += openness;
                            chamberTiles++;
                        }
                        else
                        {
                            corridorSum += openness;
                            corridorTiles++;
                        }

                        continue;
                    }

                    bool boundary = x == 0 || y == 0 || x == region.TilesX - 1 || y == region.TilesY - 1;
                    if (boundary)
                    {
                        Assert.That(height, Is.EqualTo(18f));
                    }
                    else
                    {
                        Assert.That(height, Is.InRange(7f, 12f));
                        Assert.That(height * 2f, Is.EqualTo(Mathf.Round(height * 2f)), "heights are quantised to 0.5 m");
                    }
                }
            }

            double chamberMean = chamberSum / chamberTiles;
            double corridorMean = corridorSum / corridorTiles;
            Assert.That(chamberMean, Is.GreaterThan(corridorMean + 0.2d), "chambers see more sky than corridors");
        }

        [Test]
        public void SmallRegion_StillGeneratesAValidMaze()
        {
            var settings = new RegionSettings { NodesX = 16, NodesY = 12 };
            foreach (int seed in s_seeds)
            {
                RegionData region = RegionGenerator.Generate(seed, settings);
                Assert.That(region.NodesX, Is.EqualTo(16));
                Assert.That(region.NodesY, Is.EqualTo(12));
                Assert.That(region.MainRoute.Count, Is.GreaterThan(0));
                AssertFullyReachable(region);
            }
        }

        [Test]
        public void Generation_TakesWellUnderAHundredMilliseconds()
        {
            RegionGenerator.Generate(100);
            RegionGenerator.Generate(101);

            const int runs = 12;
            var times = new List<double>(runs);
            for (int i = 0; i < runs; i++)
            {
                var watch = Stopwatch.StartNew();
                RegionGenerator.Generate(200 + i);
                watch.Stop();
                times.Add(watch.Elapsed.TotalMilliseconds);
            }

            times.Sort();
            double median = (times[runs / 2 - 1] + times[runs / 2]) * 0.5d;
            UnityEngine.Debug.Log($"[RegionGeneratorTests] generation of one 64 x 64 region: median {median:F1} ms, fastest {times[0]:F1} ms, slowest {times[runs - 1]:F1} ms");
            Assert.That(median, Is.LessThan(100d));
        }

        // Flood over the tile grid, independently of the generator's own node graph.
        private static void AssertFullyReachable(RegionData region)
        {
            int tilesX = region.TilesX;
            int tilesY = region.TilesY;
            int floorTiles = 0;
            for (int y = 0; y < tilesY; y++)
            {
                for (int x = 0; x < tilesX; x++)
                {
                    if (region.IsFloorTile(x, y))
                    {
                        floorTiles++;
                    }
                }
            }

            var visited = new bool[tilesX * tilesY];
            var queue = new Queue<Vector2Int>();
            var start = new Vector2Int(MazeMetrics.NodeToTile(region.StartNode.x), MazeMetrics.NodeToTile(region.StartNode.y));
            Assert.That(region.IsFloorTile(start.x, start.y), Is.True);
            visited[start.y * tilesX + start.x] = true;
            queue.Enqueue(start);
            int reached = 0;

            while (queue.Count > 0)
            {
                Vector2Int tile = queue.Dequeue();
                reached++;
                for (int d = 0; d < MazeDirections.Count; d++)
                {
                    int nx = tile.x + MazeDirections.Dx((MazeDirection)d);
                    int ny = tile.y + MazeDirections.Dy((MazeDirection)d);
                    if (!region.IsFloorTile(nx, ny) || visited[ny * tilesX + nx])
                    {
                        continue;
                    }

                    visited[ny * tilesX + nx] = true;
                    queue.Enqueue(new Vector2Int(nx, ny));
                }
            }

            Assert.That(reached, Is.EqualTo(floorTiles), "floor tiles that cannot be reached from the start");
        }
    }
}
