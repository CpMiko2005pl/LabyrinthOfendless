using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Building;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>Checks the meshes the geometry builder makes for a fragment.</summary>
    public sealed class FragmentMeshBuilderTests
    {
        private const float Tolerance = 0.001f;

        private RegionData _region;
        private FragmentMeshBuilder _builder;
        private readonly List<Mesh> _meshes = new List<Mesh>();

        [OneTimeSetUp]
        public void CreateRegion()
        {
            _region = RegionGenerator.Generate(1977);

            // These tests look at the walls of the tiles alone; the gatehouses and buttresses
            // of the boundary walls have their own tests in WorldLayoutTests.
            _builder = new FragmentMeshBuilder(_region) { BuildBoundaryDressing = false };
        }

        [TearDown]
        public void DestroyMeshes()
        {
            foreach (Mesh mesh in _meshes)
            {
                Object.DestroyImmediate(mesh);
            }

            _meshes.Clear();
        }

        // The floor is flat at zero everywhere but in the basin of a cistern (fragment 3,0 holds
        // one), which has its own tests in CisternBasinTests.
        [Test]
        public void Ground_IsFlatSubdividedAndFacesUp([Values(0, 3, 7)] int fragmentX, [Values(0, 4, 7)] int fragmentY)
        {
            Mesh mesh = Track(_builder.BuildGround(fragmentX, fragmentY));
            Assert.That(mesh, Is.Not.Null);
            AssertStreamsAreComplete(mesh);

            Vector3[] positions = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            Color32[] colors = mesh.colors32;
            Vector3 origin = _region.GetFragmentOrigin(fragmentX, fragmentY);
            int atWalls = 0;

            for (int i = 0; i < positions.Length; i++)
            {
                if (InBasin(positions[i] + origin) && colors[i].g == 0)
                {
                    Assert.That(positions[i].y, Is.InRange(-WaterPool.Depth - Tolerance, Tolerance), "the basin steps down from the floor");
                    Assert.That(colors[i].a, Is.EqualTo(255), "the basin counts as clear of the walls");
                    continue;
                }

                Assert.That(positions[i].y, Is.Zero);
                Assert.That(normals[i], Is.EqualTo(Vector3.up));
                Assert.That(uvs[i].x, Is.EqualTo(positions[i].x + origin.x).Within(Tolerance), "uv0.x is world x");
                Assert.That(uvs[i].y, Is.EqualTo(positions[i].z + origin.z).Within(Tolerance), "uv0.y is world z");

                bool touchesWall = TouchesWall(uvs[i].x, uvs[i].y);
                Assert.That(colors[i].a, Is.EqualTo(touchesWall ? 0 : 255), "alpha is the clearance from the walls");
                atWalls += touchesWall ? 1 : 0;

                int expectedChamber = Mathf.RoundToInt(ChamberShare(uvs[i].x, uvs[i].y) * 255f);
                Assert.That(colors[i].g, Is.EqualTo(expectedChamber), $"green is the chamber share of the floor around {uvs[i]}");
            }

            Assert.That(atWalls, Is.InRange(1, positions.Length - 1), "the fragment has ground both at the walls and away from them");

            AssertTriangles(mesh, positions, normals);
            Assert.That(mesh.bounds.min.x, Is.GreaterThanOrEqualTo(-Tolerance));
            Assert.That(mesh.bounds.min.z, Is.GreaterThanOrEqualTo(-Tolerance));
            Assert.That(mesh.bounds.max.x, Is.LessThanOrEqualTo(MazeMetrics.FragmentSize + MazeMetrics.WallThickness + Tolerance));
            Assert.That(mesh.bounds.max.z, Is.LessThanOrEqualTo(MazeMetrics.FragmentSize + MazeMetrics.WallThickness + Tolerance));
        }

        [Test]
        public void Walls_HaveNoBottomFacesAndStayInsideTheirHeight([Values(0, 3, 7)] int fragmentX, [Values(0, 4, 7)] int fragmentY)
        {
            Mesh mesh = Track(_builder.BuildWalls(fragmentX, fragmentY));
            Assert.That(mesh, Is.Not.Null);
            AssertStreamsAreComplete(mesh);

            Vector3[] positions = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            Color32[] colors = mesh.colors32;

            for (int i = 0; i < positions.Length; i++)
            {
                // Only the ceiling of a hideout and the head of its doorway look down.
                bool hideoutUnderside = Mathf.Abs(positions[i].y - FragmentMeshBuilder.HideoutRoofHeight) < Tolerance
                    || Mathf.Abs(positions[i].y - FragmentMeshBuilder.HideoutDoorHeight) < Tolerance;
                if (!hideoutUnderside)
                {
                    Assert.That(normals[i].y, Is.GreaterThanOrEqualTo(0f), "no face looks down");
                }

                Assert.That(positions[i].y, Is.InRange(0f, _region.Settings.BoundaryWallHeight + Tolerance));
                if (normals[i].y > 0.5f)
                {
                    Assert.That(colors[i].r, Is.EqualTo(255), "wall tops are fully open to the sky");
                    Assert.That(colors[i].a, Is.Zero, "wall tops lie at depth zero below the top");
                }
                else if (normals[i].y > -0.5f)
                {
                    Assert.That(uvs[i].y, Is.EqualTo(positions[i].y).Within(Tolerance), "uv0.y of a side face is the height");
                }
            }

            AssertTriangles(mesh, positions, normals);

            // Side faces: alpha is the distance below the top of the wall the face belongs to.
            Vector3 origin = _region.GetFragmentOrigin(fragmentX, fragmentY);
            int[] indices = mesh.triangles;
            int sideVertices = 0;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 normal = normals[indices[i]];
                if (normal.y > 0.5f)
                {
                    continue;
                }

                Vector3 inside = (positions[indices[i]] + positions[indices[i + 1]] + positions[indices[i + 2]]) / 3f + origin - normal * 0.5f;
                int insideX = MazeMetrics.WorldToTile(inside.x);
                int insideY = MazeMetrics.WorldToTile(inside.z);
                if (_region.IsHideoutRoomTile(insideX, insideY) || _region.IsHideoutDoorTile(insideX, insideY))
                {
                    // The ceiling and the doorway of a hideout stand on floor (HideoutTests).
                    continue;
                }

                float wallHeight = _region.GetWallHeight(insideX, insideY);
                Assert.That(wallHeight, Is.GreaterThan(0f), "a side face has its wall behind it");

                for (int corner = 0; corner < 3; corner++)
                {
                    int vertex = indices[i + corner];
                    int expected = Mathf.Clamp(Mathf.RoundToInt((wallHeight - positions[vertex].y) / FragmentMeshBuilder.TopDepthRange * 255f), 0, 255);
                    Assert.That(colors[vertex].a, Is.EqualTo(expected), "alpha is the depth below the wall top / TopDepthRange");
                    sideVertices++;
                }
            }

            Assert.That(sideVertices, Is.GreaterThan(0));
        }

        [Test]
        public void Ground_QuadsAreSplitSoThatClearanceFollowsTheWalls([Values(0, 3, 7)] int fragmentX, [Values(0, 4, 7)] int fragmentY)
        {
            // A diagonal that joined two wall-touching vertices across open floor would draw a
            // strip of "wall foot" through the corner of a room. With the split the builder
            // chooses, such a diagonal only exists where all three vertices touch walls.
            Mesh mesh = Track(_builder.BuildGround(fragmentX, fragmentY));
            Color32[] colors = mesh.colors32;
            Vector2[] uvs = mesh.uv;
            Vector3[] positions = mesh.vertices;
            Vector3 origin = _region.GetFragmentOrigin(fragmentX, fragmentY);
            int[] indices = mesh.triangles;
            int diagonals = 0;
            int floorTriangles = 0;

            for (int i = 0; i < indices.Length; i += 3)
            {
                // The pieces of a basin are not quads of the lattice.
                Vector3 centre = (positions[indices[i]] + positions[indices[i + 1]] + positions[indices[i + 2]]) / 3f + origin;
                if (InBasin(centre))
                {
                    continue;
                }

                floorTriangles++;
                for (int e = 0; e < 3; e++)
                {
                    int a = indices[i + e];
                    int b = indices[i + (e + 1) % 3];
                    int c = indices[i + (e + 2) % 3];
                    bool diagonal = Mathf.Abs(uvs[a].x - uvs[b].x) > Tolerance && Mathf.Abs(uvs[a].y - uvs[b].y) > Tolerance;
                    if (!diagonal)
                    {
                        continue;
                    }

                    diagonals++;
                    if (colors[a].a == 0 && colors[b].a == 0)
                    {
                        Assert.That(colors[c].a, Is.Zero, $"a diagonal of zero clearance crosses open floor between {uvs[a]} and {uvs[b]}");
                    }
                }
            }

            Assert.That(diagonals, Is.EqualTo(floorTriangles), "every triangle has exactly one diagonal");
        }

        [Test]
        public void Ground_MarksChambersAndCorridors_TheSameEveryBuild()
        {
            // Over the whole region the green channel holds corridors (0), chambers (255) and
            // the doorways between them, and a second builder writes exactly the same values.
            var second = new FragmentMeshBuilder(RegionGenerator.Generate(1977));
            int corridor = 0;
            int chamber = 0;
            int doorway = 0;
            for (int fy = 0; fy < _region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < _region.FragmentsX; fx++)
                {
                    Color32[] a = Track(_builder.BuildGround(fx, fy)).colors32;
                    Color32[] b = Track(second.BuildGround(fx, fy)).colors32;
                    Assert.That(b.Length, Is.EqualTo(a.Length));
                    for (int i = 0; i < a.Length; i++)
                    {
                        Assert.That(b[i].g, Is.EqualTo(a[i].g), "the chamber weight is deterministic");
                        if (a[i].g == 0)
                        {
                            corridor++;
                        }
                        else if (a[i].g == 255)
                        {
                            chamber++;
                        }
                        else
                        {
                            doorway++;
                        }
                    }
                }
            }

            Assert.That(corridor, Is.GreaterThan(0));
            Assert.That(chamber, Is.GreaterThan(0));
            Assert.That(doorway, Is.GreaterThan(0));
        }

        [Test]
        public void WholeRegion_BuildsWithinAReasonableTriangleBudget()
        {
            long triangles = 0;
            long vertices = 0;
            for (int fy = 0; fy < _region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < _region.FragmentsX; fx++)
                {
                    Mesh walls = Track(_builder.BuildWalls(fx, fy));
                    Mesh ground = Track(_builder.BuildGround(fx, fy));
                    Assert.That(walls, Is.Not.Null, $"fragment {fx},{fy} has walls");
                    Assert.That(ground, Is.Not.Null, $"fragment {fx},{fy} has ground");
                    triangles += (long)(walls.GetIndexCount(0) + ground.GetIndexCount(0)) / 3;
                    vertices += walls.vertexCount + ground.vertexCount;
                }
            }

            Debug.Log($"[FragmentMeshBuilderTests] whole region: {triangles} triangles, {vertices} vertices in {_region.FragmentsX * _region.FragmentsY} fragments");
            Assert.That(triangles, Is.InRange(50000, 1000000));
        }

        [Test]
        public void WholeRegion_HasNoTJunctions()
        {
            // For every axis: all vertex coordinates along that axis, grouped by the line they lie on.
            var lines = new Dictionary<long, List<float>>[3];
            for (int axis = 0; axis < 3; axis++)
            {
                lines[axis] = new Dictionary<long, List<float>>();
            }

            var worldMeshes = new List<(Vector3[] positions, int[] indices)>();
            for (int fy = 0; fy < _region.FragmentsY; fy++)
            {
                for (int fx = 0; fx < _region.FragmentsX; fx++)
                {
                    Vector3 origin = _region.GetFragmentOrigin(fx, fy);
                    foreach (Mesh mesh in new[] { Track(_builder.BuildWalls(fx, fy)), Track(_builder.BuildGround(fx, fy)) })
                    {
                        Vector3[] positions = mesh.vertices;
                        for (int i = 0; i < positions.Length; i++)
                        {
                            positions[i] += origin;
                            for (int axis = 0; axis < 3; axis++)
                            {
                                long key = LineKey(positions[i], axis);
                                if (!lines[axis].TryGetValue(key, out List<float> values))
                                {
                                    values = new List<float>(8);
                                    lines[axis].Add(key, values);
                                }

                                values.Add(positions[i][axis]);
                            }
                        }

                        worldMeshes.Add((positions, mesh.triangles));
                    }
                }
            }

            for (int axis = 0; axis < 3; axis++)
            {
                foreach (List<float> values in lines[axis].Values)
                {
                    values.Sort();
                }
            }

            // A vertex strictly inside an axis-aligned triangle edge is a T-junction.
            int junctions = 0;
            string firstJunction = null;
            foreach ((Vector3[] positions, int[] indices) in worldMeshes)
            {
                for (int i = 0; i < indices.Length; i += 3)
                {
                    for (int e = 0; e < 3; e++)
                    {
                        Vector3 a = positions[indices[i + e]];
                        Vector3 b = positions[indices[i + (e + 1) % 3]];
                        int axis = EdgeAxis(a, b);
                        if (axis < 0)
                        {
                            continue;
                        }

                        float low = Mathf.Min(a[axis], b[axis]) + 0.005f;
                        float high = Mathf.Max(a[axis], b[axis]) - 0.005f;
                        List<float> values = lines[axis][LineKey(a, axis)];
                        int index = values.BinarySearch(low);
                        if (index < 0)
                        {
                            index = ~index;
                        }

                        if (index < values.Count && values[index] < high)
                        {
                            junctions++;
                            firstJunction ??= $"edge {a} - {b} has a vertex at {values[index]} along axis {axis}";
                        }
                    }
                }
            }

            Assert.That(junctions, Is.Zero, firstJunction);
        }

        // The axis an edge runs along, or -1 for a diagonal.
        private static int EdgeAxis(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            bool x = Mathf.Abs(d.x) > Tolerance;
            bool y = Mathf.Abs(d.y) > Tolerance;
            bool z = Mathf.Abs(d.z) > Tolerance;
            if (x && !y && !z)
            {
                return 0;
            }

            if (!x && y && !z)
            {
                return 1;
            }

            return !x && !y && z ? 2 : -1;
        }

        // Identifies the line through a point along an axis by the two other coordinates, in centimetres.
        private static long LineKey(Vector3 point, int axis)
        {
            int u = Mathf.RoundToInt(point[(axis + 1) % 3] * 100f);
            int v = Mathf.RoundToInt(point[(axis + 2) % 3] * 100f);
            return ((long)u << 32) ^ (uint)v;
        }

        // True for a point inside or on the rim of the basin of a cistern, in region metres.
        private bool InBasin(Vector3 point)
        {
            int chamber = _region.GetChamberIndexAtTile(MazeMetrics.WorldToTile(point.x), MazeMetrics.WorldToTile(point.z));
            if (chamber < 0)
            {
                return false;
            }

            WaterPool pool = WaterPool.ForChamber(_region, _region.Chambers[chamber]);
            return pool != null && pool.RimDistance(new Vector2(point.x, point.z)) > -Tolerance;
        }

        // True when a wall tile touches the point (a point of the 2 m lattice, in region metres).
        private bool TouchesWall(float x, float z)
        {
            for (int dz = -1; dz <= 1; dz += 2)
            {
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    if (_region.IsWallTile(MazeMetrics.WorldToTile(x + dx * 0.1f), MazeMetrics.WorldToTile(z + dz * 0.1f)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Share of the floor tiles touching a lattice point that belong to a chamber.
        private float ChamberShare(float x, float z)
        {
            int floor = 0;
            int inChamber = 0;
            for (int dz = -1; dz <= 1; dz += 2)
            {
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    int tx = MazeMetrics.WorldToTile(x + dx * 0.1f);
                    int ty = MazeMetrics.WorldToTile(z + dz * 0.1f);
                    if (!_region.IsFloorTile(tx, ty))
                    {
                        continue;
                    }

                    // Points inside a tile see the same tile up to four times; the share is unchanged.
                    floor++;
                    inChamber += _region.GetChamberIndexAtTile(tx, ty) >= 0 ? 1 : 0;
                }
            }

            return floor > 0 ? inChamber / (float)floor : 0f;
        }

        [Test]
        public void CrownsRepeatAcrossPoolReuseAndLeaveTheCollisionMeshIntact()
        {
            var data = new FragmentMeshData();
            var cap = Track(new Mesh());
            var walls = Track(new Mesh());
            Mesh reference = Track(_builder.BuildWalls(3, 3));
            _builder.Fill(3, 3, data);
            data.ApplyWalls(walls);
            data.ApplyCrowns(cap);
            Assert.That(walls.vertices, Is.EqualTo(reference.vertices));
            Assert.That(walls.triangles, Is.EqualTo(reference.triangles));
            Assert.That(data.CrownTriangleCount, Is.Positive);
            AssertStreamsAreComplete(cap);
            Vector3[] first = cap.vertices;
            Vector3 origin = _region.GetFragmentOrigin(3, 3);
            foreach (Vector3 v in first)
            {
                int x = MazeMetrics.WorldToTile(v.x + origin.x);
                int z = MazeMetrics.WorldToTile(v.z + origin.z);
                Assert.That(_region.IsWallTile(x, z), Is.True);
                Assert.That(v.y - _region.GetWallHeight(x, z), Is.InRange(-.03f, .65f));
            }

            _builder.Fill(0, 0, data);
            _builder.Fill(3, 3, data);
            data.ApplyCrowns(cap);
            Assert.That(cap.vertices, Is.EqualTo(first));
        }

        private Mesh Track(Mesh mesh)
        {
            if (mesh != null)
            {
                _meshes.Add(mesh);
            }

            return mesh;
        }

        private static void AssertStreamsAreComplete(Mesh mesh)
        {
            int count = mesh.vertexCount;
            Assert.That(count, Is.GreaterThan(0));
            Assert.That(mesh.normals.Length, Is.EqualTo(count));
            Assert.That(mesh.tangents.Length, Is.EqualTo(count));
            Assert.That(mesh.uv.Length, Is.EqualTo(count));

            Assert.That(mesh.colors32.Length, Is.EqualTo(count));
        }

        // Every triangle faces the way its vertex normals say, and no edge is longer than 2 m.
        private static void AssertTriangles(Mesh mesh, Vector3[] positions, Vector3[] normals)
        {
            int[] indices = mesh.triangles;
            Assert.That(indices.Length % 3, Is.Zero);
            float longestSide = FragmentMeshBuilder.MaxQuadSize + Tolerance;

            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector3 a = positions[indices[i]];
                Vector3 b = positions[indices[i + 1]];
                Vector3 c = positions[indices[i + 2]];
                Vector3 faceNormal = Vector3.Cross(b - a, c - a);
                Assert.That(faceNormal.sqrMagnitude, Is.GreaterThan(0f), "degenerate triangle");
                Assert.That(Vector3.Dot(faceNormal.normalized, normals[indices[i]]), Is.GreaterThan(0.99f), "winding disagrees with the normal");

                Vector3 size = Vector3.Max(a, Vector3.Max(b, c)) - Vector3.Min(a, Vector3.Min(b, c));
                Assert.That(Mathf.Max(size.x, Mathf.Max(size.y, size.z)), Is.LessThanOrEqualTo(longestSide));
            }
        }
    }
}
