using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Vertices and indices of one foliage mesh, filled away from the main thread and handed
    /// to a <see cref="Mesh"/> on it. The arrays grow as needed and are reused between meshes.
    /// </summary>
    public sealed class FoliageMeshData
    {
        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices
            | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        // The wind moves vertices; the bounds leave room for it.
        private const float BoundsMargin = 0.5f;

        private FoliageVertex[] _vertices = new FoliageVertex[16384];
        private int[] _indices = new int[32768];

        // Indices narrowed for the upload. One buffer for all, used on the main thread only:
        // a buffer per instance would have every pooled instance grow its own while the world streams.
        private static ushort[] s_shortIndices = new ushort[65536];
        private Vector3 _min;
        private Vector3 _max;

        public int VertexCount { get; private set; }

        public int IndexCount { get; private set; }

        public int TriangleCount => IndexCount / 3;

        public bool IsEmpty => IndexCount == 0;

        /// <summary>Bounds of the vertices, with a margin for the wind.</summary>
        public Bounds Bounds
        {
            get
            {
                if (VertexCount == 0)
                {
                    return new Bounds(Vector3.zero, Vector3.zero);
                }

                var bounds = new Bounds();
                bounds.SetMinMax(_min - Vector3.one * BoundsMargin, _max + Vector3.one * BoundsMargin);
                return bounds;
            }
        }

        public void Clear()
        {
            VertexCount = 0;
            IndexCount = 0;
        }

        internal int AddVertex(Vector3 position, Vector3 normal, Vector3 tangent, float tangentSign, Color32 color, float u, float v, Vector3 volumeNormal, float fadeOrder)
        {
            if (VertexCount == _vertices.Length)
            {
                Array.Resize(ref _vertices, _vertices.Length * 2);
            }

            if (VertexCount == 0)
            {
                _min = position;
                _max = position;
            }
            else
            {
                _min = Vector3.Min(_min, position);
                _max = Vector3.Max(_max, position);
            }

            FoliageVertex vertex;
            vertex.Position = position;
            vertex.Normal = FoliageVertex.PackSigned(normal, 0f);
            vertex.Tangent = FoliageVertex.PackSigned(tangent, tangentSign);
            vertex.Color = color;
            vertex.U = FoliageVertex.PackUnit16(u);
            vertex.V = FoliageVertex.PackUnit16(v);
            vertex.Volume = FoliageVertex.PackSigned(volumeNormal, Mathf.Clamp01(fadeOrder));
            _vertices[VertexCount] = vertex;
            return VertexCount++;
        }

        /// <summary>
        /// Adds the two triangles of a card whose corners were added as bottom left, bottom
        /// right, top left, top right. The front looks along cross(up, right) of the card.
        /// </summary>
        internal void AddQuad(int bottomLeft, int bottomRight, int topLeft, int topRight)
        {
            if (IndexCount + 6 > _indices.Length)
            {
                Array.Resize(ref _indices, _indices.Length * 2);
            }

            _indices[IndexCount++] = bottomLeft;
            _indices[IndexCount++] = topLeft;
            _indices[IndexCount++] = bottomRight;
            _indices[IndexCount++] = bottomRight;
            _indices[IndexCount++] = topLeft;
            _indices[IndexCount++] = topRight;
        }

        /// <summary>Hash of the vertex positions and indices, for tests.</summary>
        public ulong ComputeChecksum()
        {
            ulong hash = 14695981039346656037UL;
            unchecked
            {
                for (int i = 0; i < VertexCount; i++)
                {
                    Vector3 position = _vertices[i].Position;
                    hash = (hash ^ (uint)position.x.GetHashCode()) * 1099511628211UL;
                    hash = (hash ^ (uint)position.y.GetHashCode()) * 1099511628211UL;
                    hash = (hash ^ (uint)position.z.GetHashCode()) * 1099511628211UL;
                    hash = (hash ^ _vertices[i].Normal) * 1099511628211UL;
                    hash = (hash ^ _vertices[i].Volume) * 1099511628211UL;
                }

                for (int i = 0; i < IndexCount; i++)
                {
                    hash = (hash ^ (uint)_indices[i]) * 1099511628211UL;
                }
            }

            return hash;
        }

        /// <summary>Position of a vertex, for tests.</summary>
        public Vector3 GetPosition(int vertex)
        {
            return _vertices[vertex].Position;
        }

        /// <summary>
        /// Writes the data into a mesh and uploads it; the mesh keeps no copy in main memory.
        /// Main thread only.
        /// </summary>
        public void ApplyTo(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertexBufferParams(VertexCount, FoliageVertex.Layout);
            mesh.SetVertexBufferData(_vertices, 0, 0, VertexCount, 0, Quiet);

            if (VertexCount <= ushort.MaxValue)
            {
                if (s_shortIndices.Length < IndexCount)
                {
                    s_shortIndices = new ushort[Mathf.NextPowerOfTwo(IndexCount)];
                }

                ushort[] shortIndices = s_shortIndices;
                for (int i = 0; i < IndexCount; i++)
                {
                    shortIndices[i] = (ushort)_indices[i];
                }

                mesh.SetIndexBufferParams(IndexCount, IndexFormat.UInt16);
                mesh.SetIndexBufferData(shortIndices, 0, 0, IndexCount, Quiet);
            }
            else
            {
                mesh.SetIndexBufferParams(IndexCount, IndexFormat.UInt32);
                mesh.SetIndexBufferData(_indices, 0, 0, IndexCount, Quiet);
            }

            Bounds bounds = Bounds;
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, IndexCount) { vertexCount = VertexCount, bounds = bounds }, Quiet);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
        }
    }
}
