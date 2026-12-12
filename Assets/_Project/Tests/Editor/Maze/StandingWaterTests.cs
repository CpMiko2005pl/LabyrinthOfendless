using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Lands;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// The standing water of the Misty Marshes: how much of the floor it covers, where it
    /// never stands, how deep it gets, that the ground mesh and the water surface follow it,
    /// and that the same region always gets the same water.
    /// </summary>
    public sealed class StandingWaterTests
    {
        private const int Seed = 1977;
        private const float Sample = 0.5f;

        private static readonly List<RegionBundle> s_marshes = new List<RegionBundle>();

        [OneTimeSetUp]
        public void GenerateMarshes()
        {
            LandMap.HomeOverride = null;
            s_marshes.Clear();
            for (int x = -6; x <= 6 && s_marshes.Count < 3; x++)
            {
                var coordinates = new Vector2Int(x, 1);
                if (LandMap.Of(Seed, coordinates) == LandKind.MistyMarshes)
                {
                    s_marshes.Add(RegionBundle.Generate(Seed, coordinates, null));
                }
            }

            Assert.That(s_marshes.Count, Is.EqualTo(3), "three marsh regions in row 1");
        }

        [Test]
        public void TheOvergrownWalls_HaveNoStandingWater()
        {
            Assert.That(RegionGenerator.Generate(Seed).Water, Is.Null);
            Assert.That(LandProfiles.Of(LandKind.DeadForest).HasStandingWater, Is.False, "the forest looks overgrown for now");
        }

        [Test]
        public void TheWater_CoversThirtyFiveToFiftyFivePercentOfTheFloor()
        {
            foreach (RegionBundle bundle in s_marshes)
            {
                RegionData region = bundle.Region;
                RegionWater water = region.Water;
                Assert.That(water, Is.Not.Null);
                int floor = 0;
                int wet = 0;
                for (float z = Sample * 0.5f; z < region.SizeZ; z += Sample)
                {
                    int ty = MazeMetrics.WorldToTile(z);
                    for (float x = Sample * 0.5f; x < region.SizeX; x += Sample)
                    {
                        int tx = MazeMetrics.WorldToTile(x);
                        if (!region.IsFloorTile(tx, ty) || region.IsBoundaryTile(tx, ty))
                        {
                            continue;
                        }

                        floor++;
                        if (water.WaterDepth(x, z) > 0f)
                        {
                            wet++;
                        }
                    }
                }

                float share = wet / (float)floor;
                Assert.That(share, Is.InRange(0.35f, 0.55f), $"region {region.Coordinates}: {share:P1} of the floor under water");
            }
        }

        [Test]
        public void TheWater_IsNeverDeeperThanThirtyFiveCentimetres()
        {
            LandProfile marsh = LandProfiles.Marsh;
            Assert.That(marsh.WaterSurface + marsh.FloodDepth, Is.LessThanOrEqualTo(0.35f));
            Assert.That(marsh.WaterSurface, Is.InRange(-0.08f, -0.01f), "the surface lies a few centimetres below the dry floor");

            foreach (RegionBundle bundle in s_marshes)
            {
                RegionData region = bundle.Region;
                float deepest = 0f;
                for (float z = 0f; z < region.SizeZ; z += Sample)
                {
                    for (float x = 0f; x < region.SizeX; x += Sample)
                    {
                        deepest = Mathf.Max(deepest, region.Water.WaterDepth(x, z));
                    }
                }

                Assert.That(deepest, Is.LessThanOrEqualTo(0.35f));
                Assert.That(deepest, Is.GreaterThan(0.2f), "deep enough to wade");
            }
        }

        [Test]
        public void HideoutsGatesAndDoors_StayDry()
        {
            foreach (RegionBundle bundle in s_marshes)
            {
                RegionData region = bundle.Region;
                RegionWater water = region.Water;
                for (int ty = 0; ty < region.TilesY; ty++)
                {
                    for (int tx = 0; tx < region.TilesX; tx++)
                    {
                        bool keepDry = region.IsHideoutRoomTile(tx, ty) || region.IsHideoutDoorTile(tx, ty) || region.IsGateTile(tx, ty);
                        if (keepDry)
                        {
                            Assert.That(water.IsFloodedTile(tx, ty), Is.False, $"tile {tx},{ty} of {region.Coordinates}");
                            AssertTileDry(region, tx, ty);
                        }
                    }
                }

                foreach (Vector2Int hideout in region.Hideouts)
                {
                    MazeDirection door = region.GetHideoutDoor(hideout.x, hideout.y);
                    var front = new Vector2Int(hideout.x + MazeDirections.Dx(door), hideout.y + MazeDirections.Dy(door));
                    Assert.That(water.IsFloodedNode(front.x, front.y), Is.False, "the first tile at a hideout door");
                    AssertTileDry(region, MazeMetrics.NodeToTile(front.x), MazeMetrics.NodeToTile(front.y));
                }

                for (int side = 0; side < MazeDirections.Count; side++)
                {
                    Vector2Int gate = region.GetGateNode((MazeDirection)side);
                    Assert.That(water.IsFloodedNode(gate.x, gate.y), Is.False, "the node at a gate");
                    AssertTileDry(region, MazeMetrics.NodeToTile(gate.x), MazeMetrics.NodeToTile(gate.y));
                }

                foreach (Vector2Int loot in region.LootNodes)
                {
                    Assert.That(water.IsFloodedNode(loot.x, loot.y), Is.False, "loot lies on the dry");
                }
            }
        }

        [Test]
        public void TheWater_ComesInStretches_NotSingleTiles()
        {
            foreach (RegionBundle bundle in s_marshes)
            {
                RegionData region = bundle.Region;
                RegionWater water = region.Water;
                Assert.That(water.FloodedNodeCount, Is.GreaterThan(water.EligibleNodeCount / 3));
                for (int y = 0; y < region.NodesY; y++)
                {
                    for (int x = 0; x < region.NodesX; x++)
                    {
                        if (!water.IsFloodedNode(x, y))
                        {
                            continue;
                        }

                        bool joined = false;
                        for (int side = 0; side < MazeDirections.Count && !joined; side++)
                        {
                            var direction = (MazeDirection)side;
                            int nx = x + MazeDirections.Dx(direction);
                            int ny = y + MazeDirections.Dy(direction);
                            joined = water.IsFloodedNode(nx, ny)
                                && (region.IsOpen(x, y, direction) || (region.GetChamberIndex(x, y) >= 0 && region.GetChamberIndex(x, y) == region.GetChamberIndex(nx, ny)));
                        }

                        Assert.That(joined, Is.True, $"flooded node {x},{y} of {region.Coordinates} stands alone");
                    }
                }
            }
        }

        [Test]
        public void TheSameRegion_GetsTheSameWater()
        {
            foreach (RegionBundle bundle in s_marshes)
            {
                RegionBundle again = RegionBundle.Generate(Seed, bundle.Coordinates, null);
                Assert.That(again.Region.Water.ComputeChecksum(), Is.EqualTo(bundle.Region.Water.ComputeChecksum()));
                Assert.That(RegionGenerator.Generate(Seed, bundle.Coordinates).Water.ComputeChecksum(),
                    Is.EqualTo(RegionGenerator.Generate(Seed, bundle.Coordinates).Water.ComputeChecksum()));
            }

            // Another seed floods other places.
            Vector2Int first = s_marshes[0].Coordinates;
            for (int seed = Seed + 1; seed < Seed + 40; seed++)
            {
                if (LandMap.Of(seed, first) == LandKind.MistyMarshes)
                {
                    Assert.That(RegionGenerator.Generate(seed, first).Water.ComputeChecksum(), Is.Not.EqualTo(s_marshes[0].Region.Water.ComputeChecksum()));
                    return;
                }
            }
        }

        [Test]
        public void PropsAndGreatTrees_StandOnDryGround()
        {
            foreach (RegionBundle bundle in s_marshes)
            {
                RegionWater water = bundle.Region.Water;
                foreach (var prop in bundle.Dressing.Props)
                {
                    Vector2 center = prop.Footprint.Center;
                    Assert.That(water.GroundHeight(center.x, center.y), Is.EqualTo(0f), $"{prop.Kind} at {center}");
                }

                foreach (var landmark in bundle.Landmarks)
                {
                    if (!landmark.IsTower)
                    {
                        Assert.That(water.GroundHeight(landmark.Position.x, landmark.Position.z), Is.EqualTo(0f));
                    }
                }
            }
        }

        [Test]
        public void TheGroundMesh_SinksUnderTheWater_AndTheSurfaceCoversIt()
        {
            RegionData region = s_marshes[0].Region;
            RegionWater water = region.Water;
            var builder = new FragmentMeshBuilder(region);
            int wetFragments = 0;
            for (int fy = 0; fy < region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < region.FragmentsX; fx++)
                {
                    Mesh ground = builder.BuildGround(fx, fy);
                    Mesh surface = builder.BuildWater(fx, fy);
                    Vector3 origin = region.GetFragmentOrigin(fx, fy);
                    float lowest = 0f;
                    foreach (Vector3 vertex in ground.vertices)
                    {
                        Vector3 point = vertex + origin;
                        Chamber chamber = region.GetChamber(MazeMetrics.WorldToNode(point.x), MazeMetrics.WorldToNode(point.z));
                        if (chamber != null && chamber.Kind == ChamberKind.Cistern)
                        {
                            continue; // the basin of a cistern has its own steps
                        }

                        Assert.That(vertex.y, Is.EqualTo(water.LatticeHeight(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.z))).Within(1e-4f));
                        lowest = Mathf.Min(lowest, vertex.y);
                    }

                    if (surface != null)
                    {
                        wetFragments++;
                        Assert.That(lowest, Is.LessThan(water.Surface), "under the surface the ground has sunk");
                        foreach (Vector3 vertex in surface.vertices)
                        {
                            Assert.That(vertex.y, Is.EqualTo(water.Surface));
                        }

                        Object.DestroyImmediate(surface);
                    }

                    Assert.That(lowest, Is.GreaterThanOrEqualTo(-LandProfiles.Marsh.FloodDepth - 1e-4f));
                    Object.DestroyImmediate(ground);
                }
            }

            Assert.That(wetFragments, Is.GreaterThan(region.FragmentsX * region.FragmentsY / 3));
        }

        [Test]
        public void ReedsGrowByTheWater_AndNoGrassGrowsInIt()
        {
            RegionData region = s_marshes[0].Region;
            RegionWater water = region.Water;
            var planner = new VegetationPlanner(region, VegetationSettings.Default);
            int reeds = 0;
            int reedsInWater = 0;
            int grass = 0;
            for (int fy = 0; fy < region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < region.FragmentsX; fx++)
                {
                    FragmentVegetationPlan plan = planner.Plan(fx, fy);
                    foreach (GroundPlant tuft in plan.GrassTufts)
                    {
                        grass++;
                        Assert.That(water.WaterDepth(tuft.Position.x, tuft.Position.z), Is.Zero, "grass in the water");
                        Assert.That(tuft.Position.y, Is.EqualTo(water.GroundHeight(tuft.Position.x, tuft.Position.z)).Within(1e-4f));
                    }

                    foreach (GroundPlant fern in plan.Ferns)
                    {
                        Assert.That(water.WaterDepth(fern.Position.x, fern.Position.z), Is.Zero, "a fern in the water");
                    }

                    foreach (GroundPlant clump in plan.Reeds)
                    {
                        reeds++;
                        reedsInWater += water.WaterDepth(clump.Position.x, clump.Position.z) > 0f ? 1 : 0;
                        Assert.That(clump.Position.y, Is.EqualTo(water.GroundHeight(clump.Position.x, clump.Position.z)).Within(1e-4f), "reeds stand on the bottom");
                        Assert.That(region.IsHideoutRoomTile(MazeMetrics.WorldToTile(clump.Position.x), MazeMetrics.WorldToTile(clump.Position.z)), Is.False);
                    }
                }
            }

            Assert.That(reeds, Is.GreaterThan(500), "a marsh region is full of reeds");
            Assert.That(reedsInWater, Is.GreaterThan(reeds / 3), "most reeds stand in the water");
            Assert.That(grass, Is.GreaterThan(0));

            // The same region in the Overgrown Walls grows no reeds at all.
            RegionData overgrown = RegionGenerator.Generate(Seed);
            FragmentVegetationPlan home = new VegetationPlanner(overgrown, VegetationSettings.Default).Plan(3, 3);
            Assert.That(home.Reeds, Is.Empty);
        }

        [Test]
        public void LargeFloodedChambers_GetDryIslands_WithWaterAllRound()
        {
            int islands = 0;
            foreach (RegionBundle bundle in s_marshes)
            {
                RegionData region = bundle.Region;
                RegionWater water = region.Water;
                islands += water.IslandCount;
                Assert.That(water.IslandCount, Is.LessThan(40), "a few islands, not a field of them");
            }

            Assert.That(islands, Is.GreaterThan(0), "the flooded chambers of three marsh regions have islands");
        }

        [Test]
        public void TheWaterSurface_KnowsTheWalls_AndGathersDebrisAlongThem()
        {
            RegionData region = s_marshes[0].Region;
            var builder = new FragmentMeshBuilder(region);
            float gatherAtWalls = 0f;
            float gatherInOpen = 0f;
            int atWalls = 0;
            int inOpen = 0;
            int alongX = 0;
            int alongZ = 0;
            int noAxis = 0;
            for (int fy = 0; fy < region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < region.FragmentsX; fx++)
                {
                    Mesh surface = builder.BuildWater(fx, fy);
                    if (surface == null)
                    {
                        continue;
                    }

                    foreach (Vector4 tangent in surface.tangents)
                    {
                        // Along a corridor, or nothing in junctions and chambers.
                        Assert.That(tangent.y, Is.EqualTo(0f));
                        if (tangent.x == 1f && tangent.z == 0f)
                        {
                            alongX++;
                        }
                        else if (tangent.x == 0f && tangent.z == 1f)
                        {
                            alongZ++;
                        }
                        else
                        {
                            Assert.That(tangent.x == 0f && tangent.z == 0f, "tangent " + tangent);
                            noAxis++;
                        }
                    }

                    foreach (Color32 color in surface.colors32)
                    {
                        Assert.That(color.a, Is.EqualTo(255));
                        if (color.g >= 250)
                        {
                            gatherAtWalls += color.b / 255f;
                            atWalls++;
                        }
                        else if (color.g == 0)
                        {
                            gatherInOpen += color.b / 255f;
                            inOpen++;
                        }
                    }

                    Object.DestroyImmediate(surface);
                }
            }

            Assert.That(atWalls, Is.GreaterThan(100), "water reaches the foot of the walls");
            Assert.That(inOpen, Is.GreaterThan(100), "and lies in the open");
            Assert.That(gatherAtWalls / atWalls, Is.GreaterThan(gatherInOpen / inOpen + 0.2f), "duckweed and leaves gather along the walls");
            Assert.That(alongX, Is.GreaterThan(20), "the water knows corridors along x");
            Assert.That(alongZ, Is.GreaterThan(20), "and along z");
            Assert.That(noAxis, Is.GreaterThan(20), "and the junctions and chambers");
        }

        private static void AssertTileDry(RegionData region, int tx, int ty)
        {
            RegionWater water = region.Water;
            for (float z = MazeMetrics.TileMin(ty) + 0.1f; z < MazeMetrics.TileMax(ty); z += 0.4f)
            {
                for (float x = MazeMetrics.TileMin(tx) + 0.1f; x < MazeMetrics.TileMax(tx); x += 0.4f)
                {
                    Assert.That(water.WaterDepth(x, z), Is.EqualTo(0f), $"water at {x:F1},{z:F1} on tile {tx},{ty} of {region.Coordinates}");
                }
            }
        }
    }
}
