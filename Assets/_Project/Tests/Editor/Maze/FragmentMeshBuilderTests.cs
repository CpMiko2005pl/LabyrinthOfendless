using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Building;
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
            _builder = new FragmentMeshBuilder(_region);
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

        [Test]
        public void Ground_IsFlatSubdividedAndFacesUp([Values(0, 3, 7)] int fragmentX, [Values(0, 4, 7)] int fragmentY)
        {
            Mesh mesh = Track(_builder.BuildGround(fragmentX, fragmentY));
            Assert.That(mesh, Is.Not.Null);
            AssertStreamsAreComplete(mesh);

            Vector3[] positions = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector2[] uvs = mesh.uv;
            Vector3 origin = _region.GetFragmentOrigin(fragmentX, fragmentY);

            for (int i = 0; i < positions.Length; i++)
            {
                Assert.That(positions[i].y, Is.Zero);
                Assert.That(normals[i], Is.EqualTo(Vector3.up));
                Assert.That(uvs[i].x, Is.EqualTo(positions[i].x + origin.x).Within(Tolerance), "uv0.x is world x");
                Assert.That(uvs[i].y, Is.EqualTo(positions[i].z + origin.z).Within(Tolerance), "uv0.y is world z");
            }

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
                Assert.That(normals[i].y, Is.GreaterThanOrEqualTo(0f), "no face looks down");
                Assert.That(positions[i].y, Is.InRange(0f, _region.Settings.BoundaryWallHeight + Tolerance));
                if (normals[i].y > 0.5f)
                {
                    Assert.That(colors[i].r, Is.EqualTo(255), "wall tops are fully open to the sky");
                }
                else
                {
                    Assert.That(uvs[i].y, Is.EqualTo(positions[i].y).Within(Tolerance), "uv0.y of a side face is the height");
                }
            }

            AssertTriangles(mesh, positions, normals);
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

            Color32[] colors = mesh.colors32;
            Assert.That(colors.Length, Is.EqualTo(count));
            foreach (Color32 color in colors)
            {
                Assert.That(color.a, Is.EqualTo(255));
            }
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
