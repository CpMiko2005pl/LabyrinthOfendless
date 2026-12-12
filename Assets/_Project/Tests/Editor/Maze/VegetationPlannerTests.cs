using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>Checks where the ivy, grass and ferns of a region are planted and how much of them there is.</summary>
    public sealed class VegetationPlannerTests
    {
        private const int Seed = 1977;

        // Triangles of the whole region; the frame-time budget was measured against these.
        private const int IvyTriangleBudget = 1200000;
        private const int GrassTriangleBudget = 500000;
        private const int FernTriangleBudget = 150000;

        // A walker keeps to the middle of a corridor; this far to either side of its axis is bare.
        private const float CorridorCentreClearance = 1f;

        // A leaf may dip this far into the stone before it counts as inside the wall.
        private const float WallSlack = 0.03f;

        // Ivy never reaches further from the face it grows on than this.
        private const float IvyReach = 0.6f;

        private RegionData _region;
        private VegetationSettings _settings;
        private VegetationPlanner _planner;
        private FragmentVegetationPlan[,] _plans;

        [OneTimeSetUp]
        public void PlanRegion()
        {
            _region = RegionGenerator.Generate(Seed);
            _settings = VegetationSettings.Default;
            _planner = new VegetationPlanner(_region);
            _plans = new FragmentVegetationPlan[_region.FragmentsX, _region.FragmentsY];

            for (int fy = 0; fy < _region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < _region.FragmentsX; fx++)
                {
                    _plans[fx, fy] = _planner.Plan(fx, fy);
                }
            }
        }

        [Test]
        public void Plan_IsTheSameForTheSameSeed([Values(0, 4, 7)] int fragmentX, [Values(0, 1, 6)] int fragmentY)
        {
            // A second region and planner, built from nothing but the seed.
            var planner = new VegetationPlanner(RegionGenerator.Generate(Seed));
            FragmentVegetationPlan again = planner.Plan(fragmentX, fragmentY);
            FragmentVegetationPlan first = _plans[fragmentX, fragmentY];

            Assert.That(again.IvyLeaves.Count, Is.EqualTo(first.IvyLeaves.Count));
            Assert.That(again.IvyStems.Count, Is.EqualTo(first.IvyStems.Count));
            Assert.That(again.GrassTufts.Count, Is.EqualTo(first.GrassTufts.Count));
            Assert.That(again.Ferns.Count, Is.EqualTo(first.Ferns.Count));
            Assert.That(again.ComputeChecksum(), Is.EqualTo(first.ComputeChecksum()));

            // Planning into a used plan gives the same result as planning into a new one.
            FragmentVegetationPlan reused = planner.Plan((fragmentX + 1) % _region.FragmentsX, fragmentY);
            planner.Plan(fragmentX, fragmentY, reused);
            Assert.That(reused.ComputeChecksum(), Is.EqualTo(first.ComputeChecksum()));
        }

        [Test]
        public void Meshes_AreTheSameForTheSameSeed()
        {
            var builder = new VegetationMeshBuilder();
            var ivy = new FoliageMeshData();
            var grass = new FoliageMeshData();
            var ferns = new FoliageMeshData();
            Vector3 origin = _region.GetFragmentOrigin(4, 0);

            builder.Build(_plans[4, 0], origin, ivy, grass, ferns);
            ulong ivySum = ivy.ComputeChecksum();
            ulong grassSum = grass.ComputeChecksum();
            ulong fernSum = ferns.ComputeChecksum();
            Assert.That(ivy.IsEmpty, Is.False, "the fragment of the start has ivy");
            Assert.That(grass.IsEmpty, Is.False);

            var planner = new VegetationPlanner(RegionGenerator.Generate(Seed));
            new VegetationMeshBuilder().Build(planner.Plan(4, 0), origin, ivy, grass, ferns);
            Assert.That(ivy.ComputeChecksum(), Is.EqualTo(ivySum));
            Assert.That(grass.ComputeChecksum(), Is.EqualTo(grassSum));
            Assert.That(ferns.ComputeChecksum(), Is.EqualTo(fernSum));
        }

        [Test]
        public void Plan_DiffersBetweenSeeds()
        {
            var other = new VegetationPlanner(RegionGenerator.Generate(Seed + 1));
            Assert.That(other.Plan(4, 0).ComputeChecksum(), Is.Not.EqualTo(_plans[4, 0].ComputeChecksum()));
        }

        [Test]
        public void GroundPlants_StandOnTheFloorClearOfTheWalls()
        {
            ForEachPlan(plan =>
            {
                AssertOnFloor(plan.GrassTufts, _settings.GrassWallMargin, "grass");
                AssertOnFloor(plan.Ferns, _settings.FernWallMargin, "fern");
            });
        }

        [Test]
        public void GroundPlants_InCorridorsKeepToTheWalls()
        {
            int inCorridors = 0;
            ForEachPlan(plan =>
            {
                foreach (GroundPlant tuft in plan.GrassTufts)
                {
                    if (tuft.ChamberIndex < 0)
                    {
                        inCorridors++;
                        Assert.That(tuft.WallDistance, Is.LessThanOrEqualTo(_settings.GrassWallBand + 0.001f),
                            $"corridor grass at {tuft.Position} grows at the foot of a wall");
                    }
                }

                foreach (GroundPlant fern in plan.Ferns)
                {
                    if (fern.ChamberIndex < 0)
                    {
                        Assert.That(fern.WallDistance, Is.LessThanOrEqualTo(_settings.FernWallBand + 0.001f),
                            $"corridor fern at {fern.Position} grows at the foot of a wall");
                    }
                }
            });

            Assert.That(inCorridors, Is.GreaterThan(1000), "corridors have tufts along their walls");
        }

        [Test]
        public void MainRoute_HasNothingInTheMiddleOfItsCorridors()
        {
            // Every corridor tile of the main route: the cells and the passages between them.
            var routeTiles = new HashSet<Vector2Int>();
            IReadOnlyList<Vector2Int> route = _region.MainRoute;
            for (int i = 0; i < route.Count; i++)
            {
                var tile = new Vector2Int(MazeMetrics.NodeToTile(route[i].x), MazeMetrics.NodeToTile(route[i].y));
                AddCorridorTile(routeTiles, tile);
                if (i + 1 < route.Count)
                {
                    var next = new Vector2Int(MazeMetrics.NodeToTile(route[i + 1].x), MazeMetrics.NodeToTile(route[i + 1].y));
                    AddCorridorTile(routeTiles, new Vector2Int((tile.x + next.x) / 2, (tile.y + next.y) / 2));
                }
            }

            Assert.That(routeTiles.Count, Is.GreaterThan(50), "the main route runs through corridors");

            int beside = 0;
            ForEachPlan(plan =>
            {
                beside += AssertOffCentre(plan.GrassTufts, routeTiles, "grass");
                beside += AssertOffCentre(plan.Ferns, routeTiles, "fern");

                // Ivy hangs on the walls of the route, never over the middle of it.
                foreach (IvyLeaf leaf in plan.IvyLeaves)
                {
                    Vector2Int tile = _region.WorldToTile(leaf.Position);
                    if (routeTiles.Contains(tile))
                    {
                        AssertOffCentre(leaf.Position, tile, "ivy");
                    }
                }
            });

            Assert.That(beside, Is.GreaterThan(0), "the main route still has plants along its walls");
        }

        [Test]
        public void Ivy_GrowsOnWallFacesAndNotInsideWalls()
        {
            int leaves = 0;
            int sprays = 0;
            ForEachPlan(plan =>
            {
                // Plain checks: there are several hundred thousand leaves.
                foreach (IvyLeaf leaf in plan.IvyLeaves)
                {
                    leaves++;
                    sprays += leaf.IsSpray ? 1 : 0;

                    // A leaf at the very end of a face may hang a finger's width past the corner.
                    Vector3 behind = leaf.Position - leaf.WallNormal * IvyReach;
                    Vector3 aside = Vector3.Cross(leaf.WallNormal, Vector3.up) * WallSlack;
                    bool hasWall = IsWallAt(behind) || IsWallAt(behind - aside) || IsWallAt(behind + aside);
                    bool aboveGround = leaf.Position.y > 0f && leaf.Position.y + leaf.Axis.y * leaf.Size > 0f;
                    bool wellFormed = leaf.Size > 0.05f && leaf.Size < 1.2f && Mathf.Abs(Vector3.Dot(leaf.Axis, leaf.Normal)) < 0.01f;

                    if (IsInsideWall(leaf.Position) || !hasWall || !aboveGround || !wellFormed)
                    {
                        Assert.Fail($"ivy leaf at {leaf.Position} (wall normal {leaf.WallNormal}, axis {leaf.Axis}, size {leaf.Size}): "
                            + $"inside a wall {IsInsideWall(leaf.Position)}, wall right behind it {hasWall}, above the ground {aboveGround}, well formed {wellFormed}");
                    }
                }

                foreach (IvyStem stem in plan.IvyStems)
                {
                    if (IsInsideWall(stem.Start) || IsInsideWall(stem.End))
                    {
                        Assert.Fail($"vine from {stem.Start} to {stem.End} is inside a wall");
                    }
                }
            });

            Assert.That(leaves, Is.GreaterThan(50000), "the region has ivy");
            Assert.That(sprays, Is.InRange(leaves / 10, leaves - 1), "ivy is a mix of sprays and single leaves");
        }

        [Test]
        public void Ivy_IsThickInPlacesAndAbsentInOthers()
        {
            int bare = 0;
            int thick = 0;
            ForEachPlan(plan =>
            {
                bare += plan.IvyLeaves.Count < 500 ? 1 : 0;
                thick += plan.IvyLeaves.Count > 5000 ? 1 : 0;
            });

            Assert.That(bare, Is.GreaterThan(4), "some fragments have next to no ivy");
            Assert.That(thick, Is.GreaterThan(4), "some fragments are overgrown");
        }

        [Test]
        public void Counts_StayInsideTheBudget()
        {
            var builder = new VegetationMeshBuilder();
            var ivy = new FoliageMeshData();
            var grass = new FoliageMeshData();
            var ferns = new FoliageMeshData();
            long ivyTriangles = 0;
            long grassTriangles = 0;
            long fernTriangles = 0;

            for (int fy = 0; fy < _region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < _region.FragmentsX; fx++)
                {
                    FragmentVegetationPlan plan = _plans[fx, fy];
                    Assert.That(plan.IvyLeaves.Count, Is.LessThanOrEqualTo(_settings.MaxIvyLeavesPerFragment));
                    Assert.That(plan.GrassCards, Is.LessThanOrEqualTo(_settings.MaxGrassCardsPerFragment));
                    Assert.That(plan.Ferns.Count, Is.LessThanOrEqualTo(_settings.MaxFernsPerFragment));

                    Vector3 origin = _region.GetFragmentOrigin(fx, fy);
                    builder.Build(plan, origin, ivy, grass, ferns);
                    ivyTriangles += ivy.TriangleCount;
                    grassTriangles += grass.TriangleCount;
                    fernTriangles += ferns.TriangleCount;

                    Assert.That(ivy.TriangleCount, Is.GreaterThanOrEqualTo(plan.IvyLeaves.Count * 2), "two triangles a leaf, and the vines");
                    // A vine wanders along its wall into the next fragment; ground plants only lean over the edge.
                    AssertInsideFragment(ivy, 9f, "ivy");
                    AssertInsideFragment(grass, 1.5f, "grass");
                    AssertInsideFragment(ferns, 1.5f, "ferns");
                }
            }

            Assert.That(ivyTriangles, Is.InRange(1, IvyTriangleBudget));
            Assert.That(grassTriangles, Is.InRange(1, GrassTriangleBudget));
            Assert.That(fernTriangles, Is.InRange(1, FernTriangleBudget));
        }

        [Test]
        public void Gardens_AreFullOfTallGrass()
        {
            var tufts = new int[_region.Chambers.Count];
            var tall = new int[_region.Chambers.Count];
            ForEachPlan(plan =>
            {
                foreach (GroundPlant tuft in plan.GrassTufts)
                {
                    if (tuft.ChamberIndex >= 0)
                    {
                        tufts[tuft.ChamberIndex]++;
                        tall[tuft.ChamberIndex] += tuft.Height > 0.6f ? 1 : 0;
                    }
                }
            });

            int gardens = 0;
            float thinnestGarden = float.MaxValue;
            float thickestOther = 0f;
            for (int i = 0; i < _region.Chambers.Count; i++)
            {
                Chamber chamber = _region.Chambers[i];
                float density = tufts[i] / (chamber.WorldSize.x * chamber.WorldSize.y);
                if (chamber.Kind == ChamberKind.Garden)
                {
                    gardens++;
                    thinnestGarden = Mathf.Min(thinnestGarden, density);
                    Assert.That(density, Is.GreaterThan(3f), $"garden {i} has more than three tufts on a square metre");
                    Assert.That(tall[i], Is.GreaterThan(tufts[i] / 10), $"garden {i} has tall grass");
                    Assert.That(tall[i], Is.LessThan(tufts[i] * 9 / 10), $"the grass of garden {i} is uneven");
                }
                else
                {
                    thickestOther = Mathf.Max(thickestOther, density);
                }
            }

            Assert.That(gardens, Is.GreaterThan(0), "the region has gardens");
            Assert.That(thinnestGarden, Is.GreaterThan(thickestOther * 1.5f), "no other chamber is as grassy as a garden");
        }

        [Test]
        public void Ferns_GrowInCisternsAndInTheShade()
        {
            int inCisterns = 0;
            int atWalls = 0;
            ForEachPlan(plan =>
            {
                foreach (GroundPlant fern in plan.Ferns)
                {
                    bool cistern = fern.ChamberIndex >= 0 && _region.Chambers[fern.ChamberIndex].Kind == ChamberKind.Cistern;
                    inCisterns += cistern ? 1 : 0;
                    atWalls += fern.WallDistance <= _settings.FernWallBand + 0.001f ? 1 : 0;
                    Assert.That(cistern || fern.WallDistance <= _settings.FernWallBand + 0.001f, Is.True,
                        $"fern at {fern.Position} is at a wall foot or in a cistern");
                }
            });

            Assert.That(inCisterns, Is.GreaterThan(20));
            Assert.That(atWalls, Is.GreaterThan(200));
        }

        private void ForEachPlan(System.Action<FragmentVegetationPlan> action)
        {
            foreach (FragmentVegetationPlan plan in _plans)
            {
                action(plan);
            }
        }

        private void AddCorridorTile(HashSet<Vector2Int> tiles, Vector2Int tile)
        {
            if (_region.IsFloorTile(tile.x, tile.y) && _region.GetChamberIndexAtTile(tile.x, tile.y) < 0)
            {
                tiles.Add(tile);
            }
        }

        private void AssertOnFloor(List<GroundPlant> plants, float margin, string what)
        {
            foreach (GroundPlant plant in plants)
            {
                Vector3 position = plant.Position;
                bool onFloor = position.y == 0f
                    && _region.IsFloorTile(MazeMetrics.WorldToTile(position.x), MazeMetrics.WorldToTile(position.z));
                bool clear = _planner.Field.WallDistance(position.x, position.z, out _) >= margin - 0.001f;
                bool wellFormed = plant.Cards > 0 && plant.Height > 0.05f && plant.Height < 1.6f;

                if (!onFloor || !clear || !wellFormed)
                {
                    Assert.Fail($"{what} at {position} (height {plant.Height}, cards {plant.Cards}): "
                        + $"on the floor {onFloor}, clear of the walls {clear}, well formed {wellFormed}");
                }
            }
        }

        private int AssertOffCentre(List<GroundPlant> plants, HashSet<Vector2Int> routeTiles, string what)
        {
            int count = 0;
            foreach (GroundPlant plant in plants)
            {
                Vector2Int tile = _region.WorldToTile(plant.Position);
                if (routeTiles.Contains(tile))
                {
                    AssertOffCentre(plant.Position, tile, what);
                    count++;
                }
            }

            return count;
        }

        // A cell of a corridor is bare in its middle; a passage between two cells is bare
        // along its axis, which runs across its short side.
        private static void AssertOffCentre(Vector3 position, Vector2Int tile, string what)
        {
            float offsetX = Mathf.Abs(position.x - MazeMetrics.TileCenter(tile.x));
            float offsetZ = Mathf.Abs(position.z - MazeMetrics.TileCenter(tile.y));
            float fromAxis;
            if (!MazeMetrics.IsWallStrip(tile.x) && !MazeMetrics.IsWallStrip(tile.y))
            {
                fromAxis = Mathf.Max(offsetX, offsetZ);
            }
            else
            {
                fromAxis = MazeMetrics.IsWallStrip(tile.x) ? offsetZ : offsetX;
            }

            Assert.That(fromAxis, Is.GreaterThanOrEqualTo(CorridorCentreClearance),
                $"{what} at {position} is in the middle of a main-route corridor");
        }

        // Deeper than the slack inside the stone of a wall, on every side.
        private bool IsInsideWall(Vector3 point)
        {
            return IsInWallTile(point.x, point.y + WallSlack, point.z)
                && IsInWallTile(point.x - WallSlack, point.y, point.z)
                && IsInWallTile(point.x + WallSlack, point.y, point.z)
                && IsInWallTile(point.x, point.y, point.z - WallSlack)
                && IsInWallTile(point.x, point.y, point.z + WallSlack);
        }

        private bool IsWallAt(Vector3 point)
        {
            return _region.IsWallTile(MazeMetrics.WorldToTile(point.x), MazeMetrics.WorldToTile(point.z));
        }

        private bool IsInWallTile(float x, float y, float z)
        {
            int tileX = MazeMetrics.WorldToTile(x);
            int tileY = MazeMetrics.WorldToTile(z);
            return _region.IsWallTile(tileX, tileY) && y < _region.GetWallHeight(tileX, tileY);
        }

        private static void AssertInsideFragment(FoliageMeshData mesh, float overhang, string what)
        {
            if (mesh.IsEmpty)
            {
                return;
            }

            // Positions are relative to the fragment's corner.
            const float Tallest = 21f;
            Vector3 min = mesh.GetPosition(0);
            Vector3 max = min;
            for (int i = 1; i < mesh.VertexCount; i++)
            {
                Vector3 position = mesh.GetPosition(i);
                min = Vector3.Min(min, position);
                max = Vector3.Max(max, position);
            }

            Assert.That(min.x, Is.GreaterThan(-overhang), what);
            Assert.That(min.z, Is.GreaterThan(-overhang), what);
            Assert.That(min.y, Is.GreaterThan(-0.1f), what + " stays above the ground");
            Assert.That(max.x, Is.LessThan(MazeMetrics.FragmentSize + MazeMetrics.WallThickness + overhang), what);
            Assert.That(max.z, Is.LessThan(MazeMetrics.FragmentSize + MazeMetrics.WallThickness + overhang), what);
            Assert.That(max.y, Is.LessThan(Tallest), what);
            Assert.That(mesh.Bounds.Contains(min) && mesh.Bounds.Contains(max), Is.True, what + " lies inside its bounds");
        }
    }
}
