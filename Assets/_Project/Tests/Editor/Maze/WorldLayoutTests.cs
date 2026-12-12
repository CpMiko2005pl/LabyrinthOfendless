using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// Checks how the regions of the endless world fit together: seeds, shared boundary walls,
    /// gates and the way through each region.
    /// </summary>
    public sealed class WorldLayoutTests
    {
        private const int WorldSeed = 1977;
        private const float Tolerance = 0.001f;

        private static readonly int[] s_worldSeeds = { 1, 42, 1977, -77 };

        private static readonly Vector2Int[] s_coordinates =
        {
            new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, -1),
            new Vector2Int(3, 7), new Vector2Int(-4, 12), new Vector2Int(1000, -1000),
        };

        private static readonly Dictionary<(int, Vector2Int), RegionData> s_small = new Dictionary<(int, Vector2Int), RegionData>();

        private static RegionSettings SmallSettings => new RegionSettings { NodesX = 24, NodesY = 16, MinChambers = 3, MaxChambers = 5, EnemySpawnCount = 4 };

        private static RegionData Small(int worldSeed, Vector2Int coordinates)
        {
            if (!s_small.TryGetValue((worldSeed, coordinates), out RegionData region))
            {
                region = RegionGenerator.Generate(worldSeed, coordinates, SmallSettings);
                s_small.Add((worldSeed, coordinates), region);
            }

            return region;
        }

        [Test]
        public void RegionSeeds_ComeFromTheWorldSeedAndTheCoordinates()
        {
            var seen = new HashSet<int>();
            for (int y = -6; y <= 6; y++)
            {
                for (int x = -6; x <= 6; x++)
                {
                    var coordinates = new Vector2Int(x, y);
                    int seed = WorldLayout.RegionSeed(WorldSeed, coordinates);
                    Assert.That(WorldLayout.RegionSeed(WorldSeed, coordinates), Is.EqualTo(seed));
                    Assert.That(seen.Add(seed), Is.True, $"region {coordinates} shares its seed with another");
                    Assert.That(WorldLayout.RegionSeed(WorldSeed + 1, coordinates), Is.Not.EqualTo(seed));
                }
            }
        }

        [Test]
        public void Regions_DoNotDependOnTheOrderOfVisits()
        {
            var forward = new List<RegionData>();
            for (int i = 0; i < s_coordinates.Length; i++)
            {
                forward.Add(RegionGenerator.Generate(WorldSeed, s_coordinates[i], SmallSettings));
            }

            for (int i = s_coordinates.Length - 1; i >= 0; i--)
            {
                RegionData again = RegionGenerator.Generate(WorldSeed, s_coordinates[i], SmallSettings);
                Assert.That(again.ContentEquals(forward[i]), Is.True, $"region {s_coordinates[i]} came out differently the second time");
                Assert.That(again.Coordinates, Is.EqualTo(s_coordinates[i]));
                Assert.That(again.WorldSeed, Is.EqualTo(WorldSeed));
                Assert.That(again.Seed, Is.EqualTo(WorldLayout.RegionSeed(WorldSeed, s_coordinates[i])));
            }

            Assert.That(forward[0].ContentEquals(forward[1]), Is.False, "two regions of one world differ");
            Assert.That(forward[0].Checksum, Is.Not.EqualTo(forward[1].Checksum));
        }

        [Test]
        public void TheDefaultRegion_IsTheHomeRegion()
        {
            RegionData home = RegionGenerator.Generate(WorldSeed, SmallSettings);
            Assert.That(home.IsHome, Is.True);
            Assert.That(home.Coordinates, Is.EqualTo(WorldLayout.Home));
            Assert.That(home.ContentEquals(Small(WorldSeed, WorldLayout.Home)), Is.True);
        }

        [Test]
        public void Neighbours_AgreeOnEverySharedGate([ValueSource(nameof(s_worldSeeds))] int worldSeed)
        {
            for (int y = -2; y <= 2; y++)
            {
                for (int x = -2; x <= 2; x++)
                {
                    var coordinates = new Vector2Int(x, y);
                    RegionData region = Small(worldSeed, coordinates);

                    RegionData north = Small(worldSeed, WorldLayout.Neighbour(coordinates, MazeDirection.North));
                    Assert.That(north.GetGateNode(MazeDirection.South).x, Is.EqualTo(region.GetGateNode(MazeDirection.North).x), $"north gate of {coordinates}");
                    Assert.That(region.GetGateNode(MazeDirection.North).y, Is.EqualTo(region.NodesY - 1));
                    Assert.That(north.GetGateNode(MazeDirection.South).y, Is.Zero);

                    RegionData east = Small(worldSeed, WorldLayout.Neighbour(coordinates, MazeDirection.East));
                    Assert.That(east.GetGateNode(MazeDirection.West).y, Is.EqualTo(region.GetGateNode(MazeDirection.East).y), $"east gate of {coordinates}");
                    Assert.That(region.GetGateNode(MazeDirection.East).x, Is.EqualTo(region.NodesX - 1));
                    Assert.That(east.GetGateNode(MazeDirection.West).x, Is.Zero);

                    // The gates lie in the middle half of their walls, away from the corners.
                    Assert.That(region.GetGateNode(MazeDirection.North).x, Is.InRange(region.NodesX / 4, region.NodesX - region.NodesX / 4 - 1));
                    Assert.That(region.GetGateNode(MazeDirection.East).y, Is.InRange(region.NodesY / 4, region.NodesY - region.NodesY / 4 - 1));
                }
            }
        }

        [Test]
        public void Neighbours_RasteriseTheirSharedWallAlike([ValueSource(nameof(s_worldSeeds))] int worldSeed)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    var coordinates = new Vector2Int(x, y);
                    RegionData region = Small(worldSeed, coordinates);
                    RegionData north = Small(worldSeed, WorldLayout.Neighbour(coordinates, MazeDirection.North));
                    RegionData east = Small(worldSeed, WorldLayout.Neighbour(coordinates, MazeDirection.East));

                    for (int tx = 0; tx < region.TilesX; tx++)
                    {
                        AssertSameTile(region, tx, region.TilesY - 1, north, tx, 0);
                    }

                    for (int ty = 0; ty < region.TilesY; ty++)
                    {
                        AssertSameTile(region, region.TilesX - 1, ty, east, 0, ty);
                    }
                }
            }
        }

        private static void AssertSameTile(RegionData a, int ax, int ay, RegionData b, int bx, int by)
        {
            string where = $"{a.Coordinates} tile {ax},{ay} against {b.Coordinates} tile {bx},{by}";
            Assert.That(b.IsFloorTile(bx, by), Is.EqualTo(a.IsFloorTile(ax, ay)), where);
            Assert.That(b.GetWallHeight(bx, by), Is.EqualTo(a.GetWallHeight(ax, ay)), where);
            Assert.That(b.GetSkyOpenness(bx, by), Is.EqualTo(a.GetSkyOpenness(ax, ay)), where);
            Assert.That(b.IsGateTile(bx, by), Is.EqualTo(a.IsGateTile(ax, ay)), where);
        }

        [Test]
        public void EveryRegion_HasARouteFromItsEntranceToItsExit([ValueSource(nameof(s_worldSeeds))] int worldSeed)
        {
            foreach (Vector2Int coordinates in s_coordinates)
            {
                RegionData region = Small(worldSeed, coordinates);
                IReadOnlyList<Vector2Int> route = region.MainRoute;
                Assert.That(route.Count, Is.GreaterThan(1), $"region {coordinates} has no main route");
                Assert.That(route[0], Is.EqualTo(region.StartNode));
                Assert.That(route[route.Count - 1], Is.EqualTo(region.GetGateNode(MazeDirection.North)));

                for (int i = 1; i < route.Count; i++)
                {
                    Vector2Int step = route[i] - route[i - 1];
                    Assert.That(Mathf.Abs(step.x) + Mathf.Abs(step.y), Is.EqualTo(1));
                    MazeDirection direction = step.x > 0 ? MazeDirection.East : step.x < 0 ? MazeDirection.West : step.y > 0 ? MazeDirection.North : MazeDirection.South;
                    Assert.That(region.IsOpen(route[i - 1], direction), Is.True);
                }

                // Every gate can be walked to, so the side passages work as well.
                for (int side = 0; side < MazeDirections.Count; side++)
                {
                    Vector2Int gate = region.GetGateNode((MazeDirection)side);
                    Assert.That(region.GetPathSteps(gate.x, gate.y), Is.GreaterThanOrEqualTo(0), $"gate {(MazeDirection)side} of {coordinates}");
                    Vector2Int tile = region.GetGateTile((MazeDirection)side);
                    Assert.That(region.IsFloorTile(tile.x, tile.y), Is.True);
                    Assert.That(region.IsBoundaryTile(tile.x, tile.y), Is.True);
                }

                if (region.IsHome)
                {
                    Assert.That(region.StartChamber, Is.Not.Null);
                    Assert.That(region.StartChamber.Contains(region.StartNode), Is.True);
                    Assert.That(region.StartChamber.Contains(region.GetGateNode(MazeDirection.South)), Is.False, "the start chamber leaves the south gate its corridor");
                }
                else
                {
                    Assert.That(region.StartChamber, Is.Null, "only the home region has a start chamber");
                    Assert.That(region.StartNode, Is.EqualTo(region.GetGateNode(MazeDirection.South)), "other regions are entered at the south gate");
                    Assert.That(region.StartFacing, Is.EqualTo(MazeDirection.North));
                    foreach (Chamber chamber in region.Chambers)
                    {
                        Assert.That(chamber.Kind, Is.Not.EqualTo(ChamberKind.Start));
                    }
                }
            }
        }

        [Test]
        public void TheHomeStartChamber_StaysClearOfTheSouthGate()
        {
            for (int worldSeed = 0; worldSeed < 60; worldSeed++)
            {
                RegionData region = Small(worldSeed, WorldLayout.Home);
                Vector2Int gate = region.GetGateNode(MazeDirection.South);
                Chamber start = region.StartChamber;
                Assert.That(start, Is.Not.Null);
                Assert.That(gate.x < start.X - 1 || gate.x > start.XMax, Is.True, $"world {worldSeed}: gate column {gate.x}, start chamber {start.X}..{start.XMax - 1}");
                Assert.That(region.GetChamberIndex(gate.x, gate.y), Is.EqualTo(-1));
            }
        }

        [Test]
        public void AFragmentAtTheNorthWall_BuildsOnlyTheFacesTowardItsOwnRegion()
        {
            RegionData region = Small(WorldSeed, new Vector2Int(0, 1));
            var builder = new FragmentMeshBuilder(region);
            int fy = region.FragmentsY - 1;
            Vector3 origin = region.GetFragmentOrigin(1, fy);
            Mesh mesh = builder.BuildWalls(1, fy);
            try
            {
                Vector3[] positions = mesh.vertices;
                Vector3[] normals = mesh.normals;
                float wall = region.PitchZ - origin.z;
                int onWall = 0;
                for (int i = 0; i < positions.Length; i++)
                {
                    Assert.That(positions[i].z, Is.LessThanOrEqualTo(wall + Tolerance), "nothing is built past the face of the neighbour's wall");
                    if (positions[i].z > wall - Tolerance && positions[i].y > region.Settings.MaxWallHeight + Tolerance)
                    {
                        Assert.That(normals[i], Is.EqualTo(Vector3.back), "above the inner walls only the face looking south remains");
                        onWall++;
                    }
                }

                Assert.That(onWall, Is.GreaterThan(10), "the boundary wall has a face toward this region");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }

            // The floor of the north gateway belongs to the neighbour.
            Vector2Int gateTile = region.GetGateTile(MazeDirection.North);
            int gateFragment = region.GetGateNode(MazeDirection.North).x / MazeMetrics.FragmentNodes;
            Mesh ground = builder.BuildGround(gateFragment, fy);
            try
            {
                Assert.That(ground.bounds.max.z + region.GetFragmentOrigin(gateFragment, fy).z, Is.LessThanOrEqualTo(MazeMetrics.TileMin(gateTile.y) + Tolerance));
            }
            finally
            {
                Object.DestroyImmediate(ground);
            }
        }

        [Test]
        public void AGateway_IsARealOpeningUnderAnArch([Values(MazeDirection.South, MazeDirection.West)] MazeDirection side)
        {
            RegionData region = Small(WorldSeed, new Vector2Int(2, 3));
            RegionSettings settings = region.Settings;
            var builder = new FragmentMeshBuilder(region);
            Vector2Int node = region.GetGateNode(side);
            Vector2Int tile = region.GetGateTile(side);
            int fx = node.x / MazeMetrics.FragmentNodes;
            int fy = node.y / MazeMetrics.FragmentNodes;
            Vector3 origin = region.GetFragmentOrigin(fx, fy);

            var min = new Vector3(MazeMetrics.TileMin(tile.x), 0f, MazeMetrics.TileMin(tile.y));
            var max = new Vector3(MazeMetrics.TileMax(tile.x), settings.GateWallHeight, MazeMetrics.TileMax(tile.y));

            Mesh ground = builder.BuildGround(fx, fy);
            Mesh walls = builder.BuildWalls(fx, fy);
            try
            {
                // The floor runs through the gateway.
                bool floor = false;
                Vector3[] groundPositions = ground.vertices;
                int[] groundIndices = ground.triangles;
                for (int i = 0; i < groundIndices.Length; i += 3)
                {
                    Vector3 p = (groundPositions[groundIndices[i]] + groundPositions[groundIndices[i + 1]] + groundPositions[groundIndices[i + 2]]) / 3f + origin;
                    floor |= p.x > min.x && p.x < max.x && p.z > min.z && p.z < max.z;
                }

                Assert.That(floor, Is.True, "the gateway has a floor");

                Vector3[] positions = walls.vertices;
                Vector3[] normals = walls.normals;
                int[] indices = walls.triangles;
                // The arch springs at the height of the opening and rises by half the span.
                float crown = settings.GateWallHeight + MazeMetrics.CellSize * 0.5f;
                int soffit = 0;
                float highest = 0f;
                float highestSoffit = 0f;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 centre = (positions[indices[i]] + positions[indices[i + 1]] + positions[indices[i + 2]]) / 3f + origin;
                    bool overOpening = centre.x > min.x && centre.x < max.x && centre.z > min.z && centre.z < max.z;
                    if (!overOpening)
                    {
                        continue;
                    }

                    Assert.That(centre.y, Is.GreaterThanOrEqualTo(settings.GateWallHeight - Tolerance), "nothing blocks the opening");
                    highest = Mathf.Max(highest, centre.y);
                    if (normals[indices[i]].y < -0.5f)
                    {
                        Assert.That(centre.y, Is.InRange(settings.GateWallHeight, crown + Tolerance), "the vault stays between the springing and the crown");
                        for (int v = 0; v < 3; v++)
                        {
                            highestSoffit = Mathf.Max(highestSoffit, positions[indices[i + v]].y + origin.y);
                        }

                        soffit++;
                    }
                }

                Assert.That(soffit, Is.GreaterThan(0), "the passage has a ceiling");
                Assert.That(highestSoffit, Is.EqualTo(crown).Within(Tolerance), "the vault is a round arch");
                Assert.That(highest, Is.EqualTo(settings.BoundaryWallHeight).Within(Tolerance), "the wall carries on over the gateway");
                Assert.That(settings.BoundaryWallHeight, Is.GreaterThan(settings.MaxWallHeight + 3f), "boundary walls tower over ordinary ones");

                // The gatehouse stands proud of the wall on both faces.
                Bounds bounds = walls.bounds;
                bounds.center += origin;
                if (side == MazeDirection.South)
                {
                    Assert.That(bounds.min.z, Is.LessThan(-0.3f));
                }
                else
                {
                    Assert.That(bounds.min.x, Is.LessThan(-0.3f));
                }
            }
            finally
            {
                Object.DestroyImmediate(ground);
                Object.DestroyImmediate(walls);
            }
        }
    }
}
