using System.Collections.Generic;
using System.Runtime.InteropServices;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Merges fallen masonry into one mesh per group of blocks, at two levels of detail. Each
    /// planned block (or column drum, or chip) becomes one of the modelled pieces of the prop
    /// set (<see cref="RubblePiece"/>, Tools/blender/props/rubble.py): the piece whose
    /// proportions, turned onto any of its sides, fit the planned box best (with a little
    /// choice left to the block's seed), stretched to fill the box exactly, so the planned
    /// footprint and collider still enclose it.
    /// <para>
    /// The vertex colours feed Labyrinth/Prop with the _RUBBLE keyword: r = ambient occlusion
    /// baked into the piece (crevices), g = convexity (worn arrises), b = sky openness where the
    /// block lies, a = a random value per block (texture offset, brightness, moss).
    /// </para>
    /// </summary>
    public sealed class RubbleMeshBuilder
    {
        /// <summary>Blocks whose longest side is shorter than this become chips, metres.</summary>
        public const float ChipSize = 0.45f;

        /// <summary>Pieces whose fit is within this much of the best one may be chosen by the seed.</summary>
        public const float FitSlack = 0.35f;

        [StructLayout(LayoutKind.Sequential)]
        private struct Vertex
        {
            public Vector3 Position;
            public Vector3 Normal;
            public Color32 Color;
        }

        private sealed class Source
        {
            public RubbleShape Shape;
            public Vector3 Centre;
            public Vector3 Size;
            public Vector3[][] Positions = new Vector3[2][];
            public Vector3[][] Normals = new Vector3[2][];
            public Color32[][] Colors = new Color32[2][];
            public int[][] Indices = new int[2][];
        }

        private sealed class Level
        {
            public readonly List<Vertex> Vertices = new List<Vertex>(16384);
            public readonly List<int> Indices = new List<int>(32768);
            public Vector3 Min;
            public Vector3 Max;

            public void Clear()
            {
                Vertices.Clear();
                Indices.Clear();
                Min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            }
        }

        // Turns that put each side of a piece up, each with the long side along x or z.
        private static readonly Quaternion[] s_turns =
        {
            Quaternion.identity,
            Quaternion.Euler(0f, 90f, 0f),
            Quaternion.Euler(0f, 0f, 90f),
            Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 90f),
            Quaternion.Euler(90f, 0f, 0f),
            Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(90f, 0f, 0f),
        };

        private static readonly VertexAttributeDescriptor[] s_layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
        };

        private readonly Source[] _sources;
        private readonly Level[] _levels = { new Level(), new Level() };
        private readonly int[] _candidates = new int[64];
        private readonly float[] _scores = new float[64];
        private VegetationField _field;

        public RubbleMeshBuilder(RubblePiece[] pieces)
        {
            var sources = new List<Source>(pieces != null ? pieces.Length : 0);
            if (pieces != null)
            {
                foreach (RubblePiece piece in pieces)
                {
                    if (piece != null && piece.IsValid)
                    {
                        sources.Add(Read(piece));
                    }
                }
            }

            _sources = sources.ToArray();
            Clear();
        }

        /// <summary>The field of the region the next blocks lie in; set it before <see cref="Add"/>.</summary>
        public VegetationField Field
        {
            get => _field;
            set => _field = value;
        }

        public int BlockCount { get; private set; }

        /// <summary>Vertices of the detailed level so far.</summary>
        public int VertexCount => _levels[0].Vertices.Count;

        public int TriangleCount => _levels[0].Indices.Count / 3;

        public int CoarseTriangleCount => _levels[1].Indices.Count / 3;

        /// <summary>True when the prop set brought at least one piece.</summary>
        public bool HasPieces => _sources.Length > 0;

        public void Clear()
        {
            _levels[0].Clear();
            _levels[1].Clear();
            BlockCount = 0;
        }

        /// <summary>
        /// Adds one block and returns how many vertices it added at both levels together.
        /// <paramref name="origin"/> is the region position of the mesh's origin.
        /// </summary>
        public int Add(in PropPlacement block, Vector3 origin)
        {
            if (_sources.Length == 0)
            {
                return 0;
            }

            int piece = Choose(block, out Quaternion turn);
            Source source = _sources[piece];

            // The piece turned onto the chosen side, then stretched to the planned box.
            Vector3 turned = Abs(turn * source.Size);
            Vector3 size = block.Size;
            var scale = new Vector3(size.x / Mathf.Max(turned.x, 0.01f), size.y / Mathf.Max(turned.y, 0.01f), size.z / Mathf.Max(turned.z, 0.01f));
            Vector3 centre = block.Position - origin;
            Matrix4x4 place = Matrix4x4.TRS(centre, block.Rotation, scale) * Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-source.Centre);
            Matrix4x4 bend = Matrix4x4.TRS(Vector3.zero, block.Rotation, new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z)) * Matrix4x4.Rotate(turn);

            float openness = _field != null ? _field.GroundOpenness(block.Position.x, block.Position.z) : 1f;
            byte open = (byte)Mathf.RoundToInt(Mathf.Clamp01(openness) * 255f);
            byte random = (byte)((block.Seed >> 8) & 0xFF);

            int added = 0;
            for (int l = 0; l < 2; l++)
            {
                Level level = _levels[l];
                Vector3[] positions = source.Positions[l];
                Vector3[] normals = source.Normals[l];
                Color32[] colors = source.Colors[l];
                int[] indices = source.Indices[l];
                int start = level.Vertices.Count;
                Vector3 min = level.Min;
                Vector3 max = level.Max;
                for (int i = 0; i < positions.Length; i++)
                {
                    Vector3 p = place.MultiplyPoint3x4(positions[i]);
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                    Color32 c = colors[i];
                    level.Vertices.Add(new Vertex
                    {
                        Position = p,
                        Normal = bend.MultiplyVector(normals[i]).normalized,
                        Color = new Color32(c.r, c.g, open, random),
                    });
                }

                level.Min = min;
                level.Max = max;
                for (int i = 0; i < indices.Length; i++)
                {
                    level.Indices.Add(start + indices[i]);
                }

                added += positions.Length;
            }

            BlockCount++;
            return added;
        }

        /// <summary>
        /// The piece for a planned block and the turn that puts it on the side that fits the
        /// box best; among the pieces that fit nearly as well the block's seed decides.
        /// </summary>
        public int Choose(in PropPlacement block, out Quaternion turn)
        {
            Vector3 size = block.Size;
            RubbleShape wanted = block.Kind == PropKind.RubbleDrum ? RubbleShape.Drum
                : Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < ChipSize ? RubbleShape.Chip : RubbleShape.Block;
            if (!HasShape(wanted))
            {
                wanted = RubbleShape.Block;
            }

            int count = 0;
            float best = float.MaxValue;
            for (int p = 0; p < _sources.Length && count < _candidates.Length; p++)
            {
                Source source = _sources[p];
                if (source.Shape != wanted)
                {
                    continue;
                }

                // A drum keeps its axis along the box's x.
                int turns = wanted == RubbleShape.Drum ? 1 : s_turns.Length;
                for (int t = 0; t < turns && count < _candidates.Length; t++)
                {
                    float score = Misfit(Abs(s_turns[t] * source.Size), size);
                    _candidates[count] = p * 8 + t;
                    _scores[count] = score;
                    best = Mathf.Min(best, score);
                    count++;
                }
            }

            int fitting = 0;
            for (int i = 0; i < count; i++)
            {
                if (_scores[i] <= best + FitSlack)
                {
                    _candidates[fitting++] = _candidates[i];
                }
            }

            int pick = _candidates[(int)(block.Seed % (uint)Mathf.Max(1, fitting))];
            turn = s_turns[pick % 8];

            // Upside down or end for end now and then: the broken faces do not all look one way.
            if ((block.Seed & 0x10000u) != 0)
            {
                turn = Quaternion.Euler(0f, 180f, 0f) * turn;
            }

            if (wanted != RubbleShape.Drum && (block.Seed & 0x20000u) != 0)
            {
                turn = Quaternion.Euler(180f, 0f, 0f) * turn;
            }

            return pick / 8;
        }

        /// <summary>Writes both levels into the meshes, or returns false when nothing was added.</summary>
        public bool ApplyTo(Mesh detailed, Mesh coarse, out Bounds bounds)
        {
            bounds = default;
            if (BlockCount == 0)
            {
                return false;
            }

            Write(_levels[0], detailed);
            Write(_levels[1], coarse);
            bounds = new Bounds((_levels[0].Min + _levels[0].Max) * 0.5f, _levels[0].Max - _levels[0].Min);
            return true;
        }

        /// <summary>The shape of the piece <see cref="Choose"/> returned.</summary>
        public RubbleShape ShapeOf(int piece)
        {
            return _sources[piece].Shape;
        }

        private static void Write(Level level, Mesh mesh)
        {
            int vertices = level.Vertices.Count;
            int indices = level.Indices.Count;
            mesh.Clear();
            mesh.SetVertexBufferParams(vertices, s_layout);
            mesh.SetVertexBufferData(level.Vertices, 0, 0, vertices, 0, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
            IndexFormat format = vertices > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetIndexBufferParams(indices, format);
            if (format == IndexFormat.UInt32)
            {
                mesh.SetIndexBufferData(level.Indices, 0, 0, indices, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
            }
            else
            {
                WriteShortIndices(level.Indices, mesh);
            }

            var bounds = new Bounds((level.Min + level.Max) * 0.5f, level.Max - level.Min);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices) { bounds = bounds, vertexCount = vertices },
                MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
            mesh.bounds = bounds;
        }

        private static ushort[] s_shortIndices = new ushort[0];

        private static void WriteShortIndices(List<int> source, Mesh mesh)
        {
            int count = source.Count;
            if (s_shortIndices.Length < count)
            {
                s_shortIndices = new ushort[Mathf.NextPowerOfTwo(count)];
            }

            for (int i = 0; i < count; i++)
            {
                s_shortIndices[i] = (ushort)source[i];
            }

            mesh.SetIndexBufferData(s_shortIndices, 0, 0, count, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
        }

        private bool HasShape(RubbleShape shape)
        {
            for (int i = 0; i < _sources.Length; i++)
            {
                if (_sources[i].Shape == shape)
                {
                    return true;
                }
            }

            return false;
        }

        // How far the stretch to the box is from a uniform scale: the sum of the logarithms of
        // each axis's stretch over their geometric mean. 0 for a perfect fit.
        private static float Misfit(Vector3 piece, Vector3 box)
        {
            float sx = Mathf.Log(box.x / Mathf.Max(piece.x, 0.01f));
            float sy = Mathf.Log(box.y / Mathf.Max(piece.y, 0.01f));
            float sz = Mathf.Log(box.z / Mathf.Max(piece.z, 0.01f));
            float mean = (sx + sy + sz) / 3f;
            return Mathf.Abs(sx - mean) + Mathf.Abs(sy - mean) + Mathf.Abs(sz - mean);
        }

        private static Vector3 Abs(Vector3 v)
        {
            return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        }

        private static Source Read(RubblePiece piece)
        {
            var source = new Source { Shape = piece.Shape, Centre = piece.Bounds.center, Size = piece.Bounds.size };
            Matrix4x4 matrix = piece.Matrix;
            Matrix4x4 normalMatrix = matrix.inverse.transpose;
            for (int l = 0; l < 2; l++)
            {
                Mesh mesh = l == 0 ? piece.Detailed : piece.Coarse;
                Vector3[] positions = mesh.vertices;
                Vector3[] normals = mesh.normals;
                Color32[] colors = mesh.colors32;
                if (normals == null || normals.Length != positions.Length)
                {
                    normals = new Vector3[positions.Length];
                }

                for (int i = 0; i < positions.Length; i++)
                {
                    positions[i] = matrix.MultiplyPoint3x4(positions[i]);
                    normals[i] = normals[i] == Vector3.zero ? Vector3.up : normalMatrix.MultiplyVector(normals[i]).normalized;
                }

                if (colors == null || colors.Length != positions.Length)
                {
                    colors = new Color32[positions.Length];
                    for (int i = 0; i < colors.Length; i++)
                    {
                        colors[i] = new Color32(255, 128, 255, 255);
                    }
                }

                // The file's handedness may flip the winding once the matrix mirrors an axis.
                int[] indices = mesh.triangles;
                if (matrix.determinant < 0f)
                {
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
                    }
                }

                source.Positions[l] = positions;
                source.Normals[l] = normals;
                source.Colors[l] = colors;
                source.Indices[l] = indices;
            }

            return source;
        }
    }
}
