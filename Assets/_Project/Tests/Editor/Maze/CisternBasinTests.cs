using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// Checks the sunken basin of the cisterns: the ground mesh steps down inside the rim,
    /// stays walkable, and the water lies between the coping and the bottom.
    /// </summary>
    public sealed class CisternBasinTests
    {
        private const float Tolerance = 0.001f;

        /// <summary>CharacterController step offset of the player (PlayerMovementSettings), metres.</summary>
        private const float PlayerStepOffset = 0.4f;

        private static readonly int[] s_seeds = { 1977, 42 };

        private readonly List<Mesh> _meshes = new List<Mesh>();

        [TearDown]
        public void DestroyMeshes()
        {
            foreach (Mesh mesh in _meshes)
            {
                Object.DestroyImmediate(mesh);
            }

            _meshes.Clear();
        }

        [Test]
        public void EveryCistern_HasABasinOnTheLatticeClearOfTheWalls([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = RegionGenerator.Generate(seed);
            int cisterns = 0;
            foreach (Chamber chamber in region.Chambers)
            {
                WaterPool pool = WaterPool.ForChamber(region, chamber);
                if (chamber.Kind != ChamberKind.Cistern)
                {
                    Assert.That(pool, Is.Null, "only cisterns hold water");
                    continue;
                }

                cisterns++;
                Assert.That(pool, Is.Not.Null, $"cistern {chamber.Index} has a basin");
                foreach (float edge in new[] { pool.Min.x, pool.Min.y, pool.Max.x, pool.Max.y })
                {
                    Assert.That(Mathf.Abs(edge - Mathf.Round(edge / 2f) * 2f), Is.LessThan(Tolerance), "the rim runs along the 2 m lattice of the ground");
                }

                Assert.That(pool.Min.x - chamber.WorldMin.x, Is.GreaterThanOrEqualTo(2f - Tolerance));
                Assert.That(pool.Min.y - chamber.WorldMin.z, Is.GreaterThanOrEqualTo(2f - Tolerance));
                Assert.That(chamber.WorldMax.x - pool.Max.x, Is.GreaterThanOrEqualTo(2f - Tolerance));
                Assert.That(chamber.WorldMax.z - pool.Max.y, Is.GreaterThanOrEqualTo(2f - Tolerance));
                Assert.That(pool.Center.x, Is.EqualTo(chamber.WorldCenter.x).Within(Tolerance), "the basin is centred in its chamber");
                Assert.That(pool.Center.y, Is.EqualTo(chamber.WorldCenter.z).Within(Tolerance));
            }

            Assert.That(cisterns, Is.GreaterThan(0));
        }

        [Test]
        public void Water_LiesBelowTheRimAndAboveTheBottom()
        {
            Assert.That(WaterPool.SurfaceHeight, Is.LessThan(-0.03f), "the surface is below the coping");
            Assert.That(WaterPool.SurfaceHeight, Is.GreaterThan(-WaterPool.StepHeight), "the first step is already under water");
            Assert.That(WaterPool.Depth, Is.InRange(0.5f, 0.7f));
            Assert.That(WaterPool.StepHeight, Is.LessThanOrEqualTo(PlayerStepOffset * 0.5f), "a step is walked, not climbed");

            RegionData region = RegionGenerator.Generate(1977);
            var field = new VegetationField(region, VegetationSettings.Default);
            foreach (Chamber chamber in region.Chambers)
            {
                WaterPool pool = WaterPool.ForChamber(region, chamber);
                if (pool == null)
                {
                    continue;
                }

                Mesh water = Track(WaterMeshBuilder.Build(pool, field, Vector3.zero));
                foreach (Vector3 vertex in water.vertices)
                {
                    Assert.That(vertex.y, Is.EqualTo(WaterPool.SurfaceHeight).Within(Tolerance));
                    var point = new Vector2(vertex.x, vertex.z);
                    Assert.That(pool.ShoreDistance(point), Is.GreaterThanOrEqualTo(-Tolerance), "the sheet ends at the riser under the coping");
                    Assert.That(vertex.y, Is.GreaterThan(pool.FloorHeight(point + (pool.Center - point).normalized * 0.01f)), "the water lies above the ground under it");
                }

                Bounds bounds = water.bounds;
                Assert.That(bounds.min.x, Is.EqualTo(pool.WaterMin.x).Within(Tolerance));
                Assert.That(bounds.max.z, Is.EqualTo(pool.WaterMax.y).Within(Tolerance));

                // Depth: nothing on the coping, shallow on the first step, deepest in the middle.
                Vector2 atRim = new Vector2(pool.Min.x + 0.25f, pool.Center.y);
                Vector2 firstStep = new Vector2(pool.Min.x + WaterPool.CopingWidth + 0.25f, pool.Center.y);
                Assert.That(pool.WaterDepth(atRim), Is.Zero);
                Assert.That(pool.FloorHeight(atRim), Is.Zero);
                Assert.That(pool.WaterDepth(firstStep), Is.EqualTo(WaterPool.StepHeight + WaterPool.SurfaceHeight).Within(Tolerance));
                Assert.That(pool.WaterDepth(pool.Center), Is.EqualTo(WaterPool.MaxWaterDepth).Within(Tolerance));
                Assert.That(pool.FloorHeight(pool.Center), Is.EqualTo(-WaterPool.Depth).Within(Tolerance));
                Assert.That(pool.WaterDepth(new Vector2(pool.Min.x - 1f, pool.Center.y)), Is.Zero, "the floor around the basin is dry");
            }
        }

        [Test]
        public void GroundMesh_FollowsTheBasin_WithoutHolesOrTallSteps([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = RegionGenerator.Generate(seed);
            var builder = new FragmentMeshBuilder(region);
            int checkedChambers = 0;
            foreach (Chamber chamber in region.Chambers)
            {
                WaterPool pool = WaterPool.ForChamber(region, chamber);
                if (pool == null || checkedChambers >= 3)
                {
                    continue;
                }

                checkedChambers++;
                List<Triangle> floor = CollectGround(region, builder, chamber, out float tallestRiser, out int risers);
                Assert.That(risers, Is.GreaterThan(0), "the basin has steps");
                Assert.That(tallestRiser, Is.LessThanOrEqualTo(WaterPool.StepHeight + Tolerance), "no step is higher than the player walks");

                // Every point of the chamber floor lies under exactly one upward face, at the
                // height the pool describes.
                int below = 0;
                // The offsets keep the points off the edges and diagonals of the faces.
                for (float z = chamber.WorldMin.z + 0.17f; z < chamber.WorldMax.z; z += 0.25f)
                {
                    for (float x = chamber.WorldMin.x + 0.11f; x < chamber.WorldMax.x; x += 0.25f)
                    {
                        var point = new Vector2(x, z);
                        int hits = 0;
                        float height = float.NaN;
                        bool onEdge = false;
                        foreach (Triangle triangle in floor)
                        {
                            if (triangle.Contains(point, out float y, out bool edge))
                            {
                                hits++;
                                height = y;
                            }

                            onEdge |= edge;
                        }

                        // A point on the edge between two faces belongs to both; it proves nothing.
                        if (onEdge)
                        {
                            continue;
                        }

                        Assert.That(hits, Is.EqualTo(1), $"the ground at {point} is covered once");
                        Assert.That(height, Is.EqualTo(pool.FloorHeight(point)).Within(Tolerance), $"the height of the ground at {point}");
                        if (pool.RimDistance(point) < 0f)
                        {
                            Assert.That(height, Is.Zero, "around the basin the floor is at ground level");
                        }
                        else if (pool.ShoreDistance(point) > 0f)
                        {
                            Assert.That(height, Is.LessThan(WaterPool.SurfaceHeight), "under the water the ground is below the surface");
                            below++;
                        }

                        // Walking a quarter of a metre never meets more than one step.
                        Assert.That(Mathf.Abs(pool.FloorHeight(point) - pool.FloorHeight(point + new Vector2(0.25f, 0f))), Is.LessThanOrEqualTo(WaterPool.StepHeight + Tolerance));
                        Assert.That(Mathf.Abs(pool.FloorHeight(point) - pool.FloorHeight(point + new Vector2(0f, 0.25f))), Is.LessThanOrEqualTo(WaterPool.StepHeight + Tolerance));
                    }
                }

                Assert.That(below, Is.GreaterThan(100));
            }

            Assert.That(checkedChambers, Is.GreaterThan(0));
        }

        [Test]
        public void NavMesh_CoversTheBasinAndJoinsTheChamber()
        {
            RegionData region = RegionGenerator.Generate(1977);
            var builder = new FragmentMeshBuilder(region);
            Chamber chamber = null;
            foreach (Chamber candidate in region.Chambers)
            {
                if (candidate.Kind == ChamberKind.Cistern && (chamber == null || candidate.Width * candidate.Height < chamber.Width * chamber.Height))
                {
                    chamber = candidate;
                }
            }

            WaterPool pool = WaterPool.ForChamber(region, chamber);
            var sources = new List<NavMeshBuildSource>();
            ForEachFragment(region, chamber, (fx, fy) =>
            {
                Matrix4x4 matrix = Matrix4x4.Translate(region.GetFragmentOrigin(fx, fy));
                sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = Track(builder.BuildGround(fx, fy)), transform = matrix, area = 0 });
                sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Mesh, sourceObject = Track(builder.BuildWalls(fx, fy)), transform = matrix, area = 1 });
            });

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            Vector3 size = chamber.WorldMax - chamber.WorldMin + new Vector3(8f, 0f, 8f);
            var bounds = new Bounds(chamber.WorldCenter + Vector3.up * 2f, new Vector3(size.x, 12f, size.z));
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(data);
            try
            {
                var bottom = new Vector3(pool.Center.x, -WaterPool.Depth, pool.Center.y);
                Assert.That(NavMesh.SamplePosition(bottom, out NavMeshHit onBottom, 0.3f, NavMesh.AllAreas), Is.True, "the bottom of the basin is on the NavMesh");
                Assert.That(onBottom.position.y, Is.LessThan(-WaterPool.Depth + 0.25f));

                // Out of the basin over each of its four sides, to the floor of the chamber.
                var path = new NavMeshPath();
                foreach (Vector2 side in new[] { Vector2.left, Vector2.right, Vector2.up, Vector2.down })
                {
                    Vector2 half = (pool.Max - pool.Min) * 0.5f;
                    Vector2 shore = pool.Center + new Vector2(side.x * (half.x + 1f), side.y * (half.y + 1f));
                    Assert.That(NavMesh.SamplePosition(new Vector3(shore.x, 0f, shore.y), out NavMeshHit onShore, 0.5f, NavMesh.AllAreas), Is.True, $"the shore at {shore} is on the NavMesh");
                    Assert.That(NavMesh.CalculatePath(onBottom.position, onShore.position, NavMesh.AllAreas, path), Is.True);
                    Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), $"a walker gets from the bottom to the shore at {shore}");

                    // Straight up the steps: the way is not a detour around the basin.
                    float length = 0f;
                    Vector3[] corners = path.corners;
                    for (int i = 1; i < corners.Length; i++)
                    {
                        length += Vector3.Distance(corners[i - 1], corners[i]);
                    }

                    Assert.That(length, Is.LessThan(Vector3.Distance(onBottom.position, onShore.position) + 1.5f));
                }
            }
            finally
            {
                NavMesh.RemoveNavMeshData(instance);
                Object.DestroyImmediate(data);
            }
        }

        [Test]
        public void PlantsAndProps_KeepToTheirGround([ValueSource(nameof(s_seeds))] int seed)
        {
            RegionData region = RegionGenerator.Generate(seed);
            var planner = new VegetationPlanner(region);
            var plan = new FragmentVegetationPlan();
            for (int fy = 0; fy < region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < region.FragmentsX; fx++)
                {
                    planner.Plan(fx, fy, plan);
                    foreach (GroundPlant plant in plan.GrassTufts)
                    {
                        AssertOutsideBasin(planner.Field, plant, "grass");
                    }

                    foreach (GroundPlant plant in plan.Ferns)
                    {
                        AssertOutsideBasin(planner.Field, plant, "a fern");
                    }
                }
            }

            // A prop in a basin stands on the step or the bottom under it, not at floor level.
            RegionDressing dressing = ChamberDresser.Plan(region);
            int inBasin = 0;
            foreach (PropPlacement prop in dressing.Props)
            {
                WaterPool pool = planner.Field.PoolOf(prop.Chamber);
                if (pool == null)
                {
                    continue;
                }

                float ground = pool.FloorHeight(prop.Footprint.Center);
                if (ground < 0f)
                {
                    inBasin++;
                    // A block of rubble is placed by its centre, everything else by its base.
                    float reach = prop.Kind == PropKind.RubbleBlock ? prop.Size.y : Tolerance;
                    Assert.That(prop.Position.y, Is.LessThanOrEqualTo(ground + reach), $"{prop.Kind} at {prop.Footprint.Center} was not lowered into the basin");
                }
            }

            Assert.That(inBasin, Is.GreaterThan(0), "some stones lie on the steps and in the water");
        }

        [Test]
        public void WorldWater_IsDryWithoutAWorld()
        {
            Assert.That(WorldWater.DepthAt(new Vector3(184f, 0f, 46f)), Is.Zero);
            Assert.That(WorldWater.GroundHeightAt(new Vector3(184f, 0f, 46f)), Is.Zero);
            Assert.That(WorldWater.IsInWater(Vector3.zero), Is.False);
        }

        private static void AssertOutsideBasin(VegetationField field, GroundPlant plant, string what)
        {
            WaterPool pool = field.PoolOf(plant.ChamberIndex);
            if (pool != null)
            {
                Assert.That(pool.RimDistance(new Vector2(plant.Position.x, plant.Position.z)), Is.LessThan(0f), $"{what} grows in the basin at {plant.Position}");
                Assert.That(plant.Position.y, Is.Zero);
            }
        }

        // The upward faces of the ground over a chamber, in region space, and what its vertical faces measure.
        private List<Triangle> CollectGround(RegionData region, FragmentMeshBuilder builder, Chamber chamber, out float tallestRiser, out int risers)
        {
            var triangles = new List<Triangle>();
            float tallest = 0f;
            int count = 0;
            ForEachFragment(region, chamber, (fx, fy) =>
            {
                Mesh mesh = Track(builder.BuildGround(fx, fy));
                Vector3 origin = region.GetFragmentOrigin(fx, fy);
                Vector3[] positions = mesh.vertices;
                Vector3[] normals = mesh.normals;
                int[] indices = mesh.triangles;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = positions[indices[i]] + origin;
                    Vector3 b = positions[indices[i + 1]] + origin;
                    Vector3 c = positions[indices[i + 2]] + origin;
                    Vector3 faceNormal = Vector3.Cross(b - a, c - a).normalized;
                    Assert.That(Vector3.Dot(faceNormal, normals[indices[i]]), Is.GreaterThan(0.99f), "winding agrees with the normal");
                    if (normals[indices[i]].y > 0.5f)
                    {
                        triangles.Add(new Triangle(a, b, c));
                    }
                    else
                    {
                        Assert.That(Mathf.Abs(normals[indices[i]].y), Is.LessThan(Tolerance), "a riser is upright");
                        tallest = Mathf.Max(tallest, Mathf.Max(a.y, Mathf.Max(b.y, c.y)) - Mathf.Min(a.y, Mathf.Min(b.y, c.y)));
                        count++;
                    }
                }
            });

            tallestRiser = tallest;
            risers = count;
            return triangles;
        }

        private static void ForEachFragment(RegionData region, Chamber chamber, System.Action<int, int> action)
        {
            int fx0 = chamber.X / MazeMetrics.FragmentNodes;
            int fx1 = (chamber.XMax - 1) / MazeMetrics.FragmentNodes;
            int fy0 = chamber.Y / MazeMetrics.FragmentNodes;
            int fy1 = (chamber.YMax - 1) / MazeMetrics.FragmentNodes;
            for (int fy = fy0; fy <= fy1; fy++)
            {
                for (int fx = fx0; fx <= fx1; fx++)
                {
                    action(fx, fy);
                }
            }
        }

        private Mesh Track(Mesh mesh)
        {
            _meshes.Add(mesh);
            return mesh;
        }

        private readonly struct Triangle
        {
            private readonly Vector3 _a;
            private readonly Vector3 _b;
            private readonly Vector3 _c;

            public Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                _a = a;
                _b = b;
                _c = c;
            }

            // True when the point (x, z) lies inside the triangle seen from above; y is the
            // height there. `edge`: the point lies on the outline of the triangle.
            public bool Contains(Vector2 point, out float y, out bool edge)
            {
                y = 0f;
                edge = false;
                float d = (_b.z - _c.z) * (_a.x - _c.x) + (_c.x - _b.x) * (_a.z - _c.z);
                if (Mathf.Abs(d) < 1e-9f)
                {
                    return false;
                }

                float u = ((_b.z - _c.z) * (point.x - _c.x) + (_c.x - _b.x) * (point.y - _c.z)) / d;
                float v = ((_c.z - _a.z) * (point.x - _c.x) + (_a.x - _c.x) * (point.y - _c.z)) / d;
                float w = 1f - u - v;
                float least = Mathf.Min(u, Mathf.Min(v, w));
                edge = Mathf.Abs(least) < 1e-4f;
                if (least < 0f)
                {
                    return false;
                }

                y = u * _a.y + v * _b.y + w * _c.y;
                return true;
            }
        }
    }
}
