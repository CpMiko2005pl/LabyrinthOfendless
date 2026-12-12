using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Builds the fallen wall blocks of one fragment as a single mesh for the wall material:
    /// each block is a box with chamfered edges, its corners pulled in a little at random and
    /// now and then one top edge broken off into a wedge. The block stays inside the size the
    /// planner gave it, so its footprint and collider still enclose it.
    /// <para>
    /// The vertex colours follow the wall mesh (FragmentMeshBuilder): r = sky openness at the
    /// block, g = a random tint, b = the moss noise, a = metres below the block's top / 16, so
    /// the wall shader puts moss on the tops and dirt streaks down the sides.
    /// </para>
    /// </summary>
    public sealed class RubbleMeshBuilder
    {
        /// <summary>Width of the chamfer along every edge, metres.</summary>
        public const float Bevel = 0.05f;

        private const float TopDepthRange = 16f;

        private VegetationField _field;
        private readonly List<Vector3> _vertices = new List<Vector3>(4096);
        private readonly List<Vector3> _normals = new List<Vector3>(4096);
        private readonly List<Color32> _colors = new List<Color32>(4096);
        private readonly List<int> _indices = new List<int>(8192);
        private readonly Vector3[] _corners = new Vector3[8];

        public RubbleMeshBuilder(VegetationField field)
        {
            _field = field;
        }

        /// <summary>The field of the region the next blocks lie in; set it before <see cref="Add"/>.</summary>
        public VegetationField Field
        {
            get => _field;
            set => _field = value;
        }

        public int BlockCount { get; private set; }

        public void Clear()
        {
            _vertices.Clear();
            _normals.Clear();
            _colors.Clear();
            _indices.Clear();
            BlockCount = 0;
        }

        /// <summary>Adds one block. <paramref name="origin"/> is the region position of the mesh's origin.</summary>
        public void Add(in PropPlacement block, Vector3 origin)
        {
            Vector3 half = block.Size * 0.5f;
            var rng = new MazeRandom(unchecked((int)block.Seed), 0x52554242);

            // Corners pulled in by up to 12 %, and sometimes a wedge: one top edge broken off.
            int wedgeEdge = rng.Chance(0.35f) ? rng.Range(0, 4) : -1;
            float wedgeDrop = 0.25f + 0.3f * rng.NextFloat();
            for (int i = 0; i < 8; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f;
                float sy = (i & 2) == 0 ? -1f : 1f;
                float sz = (i & 4) == 0 ? -1f : 1f;
                var corner = new Vector3(
                    sx * half.x * (1f - 0.12f * rng.NextFloat()),
                    sy * half.y * (1f - 0.12f * rng.NextFloat()),
                    sz * half.z * (1f - 0.12f * rng.NextFloat()));

                bool onWedge = sy > 0f && wedgeEdge >= 0 && (wedgeEdge == 0 ? sx < 0f : wedgeEdge == 1 ? sx > 0f : wedgeEdge == 2 ? sz < 0f : sz > 0f);
                if (onWedge)
                {
                    corner.y -= 2f * half.y * wedgeDrop;
                }

                _corners[i] = corner;
            }

            Vector3 centre = block.Position - origin;
            float top = block.Top;
            float openness = _field.GroundOpenness(block.Position.x, block.Position.z);
            byte tint = (byte)rng.Range(0, 256);
            var bevel = new Vector3(Bevel / Mathf.Max(half.x, 0.05f), Bevel / Mathf.Max(half.y, 0.05f), Bevel / Mathf.Max(half.z, 0.05f));
            bevel = Vector3.Min(bevel, new Vector3(0.45f, 0.45f, 0.45f));

            int start = _vertices.Count;

            // The six faces.
            for (int axis = 0; axis < 3; axis++)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 a = FacePoint(axis, s, -1, -1, bevel);
                    Vector3 b = FacePoint(axis, s, 1, -1, bevel);
                    Vector3 c = FacePoint(axis, s, 1, 1, bevel);
                    Vector3 d = FacePoint(axis, s, -1, 1, bevel);
                    Quad(a, b, c, d);
                }
            }

            // The twelve chamfers between two faces.
            for (int a = 0; a < 3; a++)
            {
                for (int b = a + 1; b < 3; b++)
                {
                    int c = 3 - a - b;
                    for (int sa = -1; sa <= 1; sa += 2)
                    {
                        for (int sb = -1; sb <= 1; sb += 2)
                        {
                            Vector3 p0 = EdgePoint(a, sa, b, sb, c, -1, bevel, true);
                            Vector3 p1 = EdgePoint(a, sa, b, sb, c, 1, bevel, true);
                            Vector3 p2 = EdgePoint(a, sa, b, sb, c, 1, bevel, false);
                            Vector3 p3 = EdgePoint(a, sa, b, sb, c, -1, bevel, false);
                            Quad(p0, p1, p2, p3);
                        }
                    }
                }
            }

            // The eight corner triangles.
            for (int i = 0; i < 8; i++)
            {
                var s = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                Vector3 x = new Vector3(s.x, s.y * (1f - bevel.y), s.z * (1f - bevel.z));
                Vector3 y = new Vector3(s.x * (1f - bevel.x), s.y, s.z * (1f - bevel.z));
                Vector3 z = new Vector3(s.x * (1f - bevel.x), s.y * (1f - bevel.y), s.z);
                Triangle(x, y, z);
            }

            // Into the fragment's space, with flat normals facing out and the wall's vertex data.
            for (int i = start; i < _vertices.Count; i += 3)
            {
                Vector3 a = centre + block.Rotation * _vertices[i];
                Vector3 b = centre + block.Rotation * _vertices[i + 1];
                Vector3 c = centre + block.Rotation * _vertices[i + 2];
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(normal, (a + b + c) / 3f - centre) < 0f)
                {
                    (b, c) = (c, b);
                    normal = -normal;
                }

                normal = normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.up;
                _vertices[i] = a;
                _vertices[i + 1] = b;
                _vertices[i + 2] = c;
                for (int k = 0; k < 3; k++)
                {
                    Vector3 local = _vertices[i + k];
                    Vector3 region = local + origin;
                    _normals.Add(normal);
                    _colors.Add(new Color32(
                        ToByte(openness),
                        tint,
                        ToByte(_field.Moss(region.x, region.y, region.z)),
                        ToByte((top - region.y) / TopDepthRange)));
                    _indices.Add(i + k);
                }
            }

            BlockCount++;
        }

        /// <summary>Writes what was added into a mesh, or returns false when nothing was.</summary>
        public bool ApplyTo(Mesh mesh)
        {
            if (_vertices.Count == 0)
            {
                return false;
            }

            mesh.Clear();
            mesh.indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_indices, 0, true);
            return true;
        }

        public int TriangleCount => _indices.Count / 3;

        // A point of the unit box's face (axis, side) at (u, v) on the two other axes, pulled
        // in by the chamfer, then into the deformed block.
        private Vector3 FacePoint(int axis, int side, int u, int v, Vector3 bevel)
        {
            var p = new Vector3();
            int b = (axis + 1) % 3;
            int c = (axis + 2) % 3;
            p[axis] = side;
            p[b] = u * (1f - bevel[b]);
            p[c] = v * (1f - bevel[c]);
            return p;
        }

        private static Vector3 EdgePoint(int a, int sa, int b, int sb, int c, int sc, Vector3 bevel, bool onFaceA)
        {
            var p = new Vector3();
            p[c] = sc * (1f - bevel[c]);
            if (onFaceA)
            {
                p[a] = sa;
                p[b] = sb * (1f - bevel[b]);
            }
            else
            {
                p[a] = sa * (1f - bevel[a]);
                p[b] = sb;
            }

            return p;
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        // Unit-box points go through the trilinear map of the eight corners; the winding is
        // settled later from the block's centre.
        private void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            _vertices.Add(Deform(a));
            _vertices.Add(Deform(b));
            _vertices.Add(Deform(c));
        }

        private Vector3 Deform(Vector3 p)
        {
            float tx = (p.x + 1f) * 0.5f;
            float ty = (p.y + 1f) * 0.5f;
            float tz = (p.z + 1f) * 0.5f;
            Vector3 x00 = Vector3.Lerp(_corners[0], _corners[1], tx);
            Vector3 x10 = Vector3.Lerp(_corners[2], _corners[3], tx);
            Vector3 x01 = Vector3.Lerp(_corners[4], _corners[5], tx);
            Vector3 x11 = Vector3.Lerp(_corners[6], _corners[7], tx);
            Vector3 y0 = Vector3.Lerp(x00, x10, ty);
            Vector3 y1 = Vector3.Lerp(x01, x11, ty);
            return Vector3.Lerp(y0, y1, tz);
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
        }
    }
}
