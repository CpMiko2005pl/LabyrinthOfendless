using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Building
{
    /// <summary>
    /// Growing vertex and index lists for one mesh. A buffer is reused from fragment to
    /// fragment, so building the world does not allocate new lists each time. Filling it
    /// touches no Unity object and may happen on a worker thread; <see cref="ApplyTo"/> and
    /// <see cref="ToMesh"/> belong to the main thread.
    /// </summary>
    internal sealed class MeshBuffer
    {
        private readonly List<Vector3> _positions = new List<Vector3>(8192);
        private readonly List<Vector3> _normals = new List<Vector3>(8192);
        private readonly List<Vector4> _tangents = new List<Vector4>(8192);
        private readonly List<Vector2> _uvs = new List<Vector2>(8192);
        private readonly List<Color32> _colors = new List<Color32>(8192);
        private readonly List<Vector2> _extras = new List<Vector2>();
        private readonly List<int> _indices = new List<int>(32768);

        public int VertexCount => _positions.Count;

        public int TriangleCount => _indices.Count / 3;

        public void Clear()
        {
            _positions.Clear();
            _normals.Clear();
            _tangents.Clear();
            _uvs.Clear();
            _colors.Clear();
            _extras.Clear();
            _indices.Clear();
        }

        public int AddVertex(Vector3 position, Vector3 normal, Vector4 tangent, Vector2 uv, Color32 color)
        {
            _positions.Add(position);
            _normals.Add(normal);
            _tangents.Add(tangent);
            _uvs.Add(uv);
            _colors.Add(color);
            return _positions.Count - 1;
        }

        /// <summary>
        /// Adds a vertex that carries two more numbers in uv1 (the ground: soil weight and
        /// wear). A buffer holds either only such vertices or none: the stream is uploaded
        /// when every vertex has it.
        /// </summary>
        public int AddVertex(Vector3 position, Vector3 normal, Vector4 tangent, Vector2 uv, Color32 color, Vector2 extra)
        {
            _extras.Add(extra);
            return AddVertex(position, normal, tangent, uv, color);
        }

        /// <summary>Vertex alpha of a vertex added earlier.</summary>
        public byte AlphaOf(int vertex)
        {
            return _colors[vertex].a;
        }

        /// <summary>
        /// Adds the quads of a regular grid of vertices that were added row by row, starting
        /// at <paramref name="first"/>. Columns run along the face's right, rows along its up;
        /// the winding makes the face look toward cross(up, right).
        /// <para>
        /// Each quad is split along the diagonal whose two vertices have the larger alpha sum.
        /// The ground stores its clearance from the walls there, and this split keeps the
        /// interpolated value at zero along both walls of an inner corner and rounds it off
        /// around an outer one. Quads with equal sums are all split the same way.
        /// </para>
        /// </summary>
        public void AddGridQuads(int first, int columns, int rows)
        {
            int stride = columns + 1;
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int v00 = first + row * stride + column;
                    int v10 = v00 + 1;
                    int v01 = v00 + stride;
                    int v11 = v01 + 1;

                    if (_colors[v10].a + _colors[v01].a > _colors[v00].a + _colors[v11].a)
                    {
                        _indices.Add(v00);
                        _indices.Add(v01);
                        _indices.Add(v10);

                        _indices.Add(v10);
                        _indices.Add(v01);
                        _indices.Add(v11);
                    }
                    else
                    {
                        _indices.Add(v00);
                        _indices.Add(v01);
                        _indices.Add(v11);

                        _indices.Add(v00);
                        _indices.Add(v11);
                        _indices.Add(v10);
                    }
                }
            }
        }

        /// <summary>Adds one triangle; clockwise order faces the viewer.</summary>
        public void AddTriangle(int a, int b, int c)
        {
            _indices.Add(a);
            _indices.Add(b);
            _indices.Add(c);
        }

        public bool IsEmpty => _indices.Count == 0;

        /// <summary>Creates a mesh from the buffer, or returns null when the buffer is empty.</summary>
        public Mesh ToMesh(string name)
        {
            if (_indices.Count == 0)
            {
                return null;
            }

            var mesh = new Mesh { name = name };
            ApplyTo(mesh);
            return mesh;
        }

        /// <summary>Replaces the content of a mesh with the buffer. The mesh keeps its name.</summary>
        public void ApplyTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.indexFormat = _positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_positions);
            mesh.SetNormals(_normals);
            mesh.SetTangents(_tangents);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            if (_extras.Count == _positions.Count)
            {
                mesh.SetUVs(1, _extras);
            }

            mesh.SetTriangles(_indices, 0, true);
        }
    }
}
