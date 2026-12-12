using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Grows a leafless dead tree from a seed: a trunk with a flared, lobed foot that splits
    /// into two or three leaders, and four more levels of ever thinner, bent branches that
    /// reach up and out into a ragged crown. Every branch is a tube of rings; the bark is
    /// mapped from the bark part of the fallen trunk's scan, mirrored so no seam shows.
    /// Positions are in metres with the foot of the trunk at the origin.
    /// </summary>
    public sealed class DeadTreeMeshBuilder
    {
        // Per level: sides of a ring, rings along the branch, children it grows.
        private static readonly int[] s_sides = { 9, 7, 5, 4, 3 };
        private static readonly int[] s_rings = { 12, 8, 6, 4, 3 };
        private static readonly int[] s_minChildren = { 3, 3, 3, 2, 0 };
        private static readonly int[] s_maxChildren = { 5, 5, 4, 4, 0 };

        // The bark of dead_tree_trunk_02: the lower nine tenths of its texture are one sheet of bark.
        private const float BarkU0 = 0.04f;
        private const float BarkU1 = 0.96f;
        private const float BarkV0 = 0.04f;
        private const float BarkV1 = 0.86f;
        private const float BarkTile = 1.4f;

        private readonly List<Vector3> _vertices = new List<Vector3>(8192);
        private readonly List<Vector3> _normals = new List<Vector3>(8192);
        private readonly List<Vector2> _uvs = new List<Vector2>(8192);
        private readonly List<int> _indices = new List<int>(24576);

        // The axis of the branch being grown, one set per level: a branch only grows branches
        // of the next level, so a set is never needed twice at once and nothing is allocated per branch.
        private readonly Vector3[][] _points = AxisArrays<Vector3>();
        private readonly float[][] _radii = AxisArrays<float>();
        private readonly Vector3[][] _tangents = AxisArrays<Vector3>();
        private MazeRandom _rng;
        private float _height;

        public int TriangleCount => _indices.Count / 3;

        private static T[][] AxisArrays<T>()
        {
            var arrays = new T[s_rings.Length][];
            for (int level = 0; level < arrays.Length; level++)
            {
                arrays[level] = new T[s_rings[level] + 1];
            }

            return arrays;
        }

        /// <summary>Radius of the trunk just above its flared foot, metres.</summary>
        public static float TrunkRadius(float height)
        {
            return 0.1f + 0.022f * height;
        }

        /// <summary>
        /// The shape of a tree packed into a placement's scale: the height in y; the crown
        /// pressed across the tree's x axis to <paramref name="squeeze"/> of its width (1 keeps
        /// it round), as a tree grown up a narrow gap between walls; the whole tree leaning
        /// toward +x by <paramref name="lean"/> metres per metre of height. (h, h, h) is a
        /// round, upright tree.
        /// </summary>
        public static Vector3 ShapeScale(float height, float squeeze, float lean)
        {
            return new Vector3(height * squeeze, height, height * (1f + lean));
        }

        /// <summary>Reads what <see cref="ShapeScale"/> packed.</summary>
        public static void ReadShape(Vector3 scale, out float height, out float squeeze, out float lean)
        {
            height = scale.y;
            if (height <= 0f)
            {
                squeeze = 1f;
                lean = 0f;
                return;
            }

            squeeze = Mathf.Clamp(scale.x / height, 0.2f, 1f);
            lean = Mathf.Clamp(scale.z / height - 1f, -0.5f, 0.5f);
        }

        /// <summary>Grows a tree of the given height into a new mesh.</summary>
        public Mesh Build(uint seed, float height)
        {
            var mesh = new Mesh { name = "Dead Tree" };
            BuildInto(mesh, seed, height);
            return mesh;
        }

        /// <summary>Grows a tree of the given height into an existing mesh, replacing what it held.</summary>
        public void BuildInto(Mesh mesh, uint seed, float height)
        {
            BuildInto(mesh, seed, height, 1f, 0f);
        }

        /// <summary>Grows a pressed or leaning tree (see <see cref="ShapeScale"/>) into an existing mesh.</summary>
        public void BuildInto(Mesh mesh, uint seed, float height, float squeeze, float lean)
        {
            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _indices.Clear();
            _rng = new MazeRandom(unchecked((int)seed), 0x54524545);
            _height = height;

            // A slight lean, the trunk itself up to where it forks.
            Vector3 leanDirection = new Vector3(RandomSigned() * 0.08f, 1f, RandomSigned() * 0.08f).normalized;
            Grow(0, new Vector3(0f, -0.15f, 0f), leanDirection, height * RandomRange(0.42f, 0.55f), TrunkRadius(height), 0f);
            if (squeeze < 0.999f || Mathf.Abs(lean) > 0.001f)
            {
                Shape(squeeze, lean);
            }

            mesh.Clear();
            mesh.indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_indices, 0, true);
            mesh.RecalculateTangents();
        }

        // Presses the crown across x above the foot and shears the tree toward +x; the
        // normals follow the inverse transpose of the same map.
        private void Shape(float squeeze, float lean)
        {
            for (int i = 0; i < _vertices.Count; i++)
            {
                Vector3 p = _vertices[i];
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.2f, 3.5f, p.y));
                float sx = Mathf.Lerp(1f, squeeze, k);
                float height = Mathf.Max(p.y, 0f);
                _vertices[i] = new Vector3(p.x * sx + lean * height, p.y, p.z);

                Vector3 n = _normals[i];
                float nx = n.x / sx;
                _normals[i] = new Vector3(nx, n.y - lean * nx, n.z).normalized;
            }
        }

        private void Grow(int level, Vector3 start, Vector3 direction, float length, float radius, float vOffset)
        {
            int sides = s_sides[level];
            int rings = s_rings[level];
            float tipShare = level == 0 ? 0.55f : 0.18f;

            // The axis: each segment turns a little at random, upward for young branches, and
            // long low limbs sag toward their tips.
            Vector3[] points = _points[level];
            float[] radii = _radii[level];
            Vector3[] tangents = _tangents[level];
            points[0] = start;
            Vector3 heading = direction.normalized;
            float segment = length / rings;
            float wobble = level == 0 ? 0.08f : 0.22f + 0.05f * level;
            float rise = level == 0 ? 0f : 0.06f + 0.03f * (4 - level);
            float sag = level >= 1 && level <= 2 ? 0.05f : 0f;

            for (int i = 0; i <= rings; i++)
            {
                float t = i / (float)rings;
                radii[i] = radius * Mathf.Lerp(1f, tipShare, Mathf.Pow(t, 0.85f));
                if (i > 0)
                {
                    Vector3 turn = new Vector3(RandomSigned(), RandomSigned() * 0.5f, RandomSigned()) * wobble;
                    heading = (heading + turn + Vector3.up * rise - Vector3.up * (sag * t * (1f - Mathf.Abs(heading.y)))).normalized;
                    points[i] = points[i - 1] + heading * segment;
                }
            }

            for (int i = 0; i <= rings; i++)
            {
                Vector3 forward = i < rings ? points[i + 1] - points[i] : points[i] - points[i - 1];
                Vector3 back = i > 0 ? points[i] - points[i - 1] : forward;
                tangents[i] = (forward.normalized + back.normalized).normalized;
            }

            // The trunk's foot flares out into lobes that run into the ground.
            float lobePhase = _rng.NextFloat() * Mathf.PI * 2f;
            Vector3 side = Vector3.Cross(tangents[0], Mathf.Abs(tangents[0].y) < 0.9f ? Vector3.up : Vector3.right).normalized;

            int first = _vertices.Count;
            float circumference = 2f * Mathf.PI * radius;
            int wraps = Mathf.Max(1, Mathf.RoundToInt(circumference / BarkTile));
            float travelled = vOffset;
            for (int i = 0; i <= rings; i++)
            {
                if (i > 0)
                {
                    travelled += Vector3.Distance(points[i], points[i - 1]);
                }

                Vector3 axis = tangents[i];
                side = Vector3.Normalize(side - axis * Vector3.Dot(side, axis));
                Vector3 up = Vector3.Cross(axis, side);
                float flare = 0f;
                if (level == 0)
                {
                    float foot = Mathf.Clamp01(1f - (points[i].y - start.y) / (0.9f + 0.05f * _height));
                    flare = foot * foot * 0.9f;
                }

                for (int s = 0; s <= sides; s++)
                {
                    float angle = s / (float)sides * Mathf.PI * 2f;
                    float lobes = level == 0 ? 1f + flare * (0.55f + 0.45f * Mathf.Sin(angle * 4f + lobePhase)) : 1f;
                    Vector3 normal = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    _vertices.Add(points[i] + normal * (radii[i] * lobes));
                    _normals.Add(normal);
                    float u = Mirror(s / (float)sides * wraps);
                    float v = Mirror(travelled / BarkTile);
                    _uvs.Add(new Vector2(Mathf.Lerp(BarkU0, BarkU1, u), Mathf.Lerp(BarkV0, BarkV1, v)));
                }
            }

            for (int i = 0; i < rings; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = first + i * (sides + 1) + s;
                    int b = a + sides + 1;
                    _indices.Add(a);
                    _indices.Add(a + 1);
                    _indices.Add(b);
                    _indices.Add(a + 1);
                    _indices.Add(b + 1);
                    _indices.Add(b);
                }
            }

            if (level + 1 >= s_sides.Length)
            {
                return;
            }

            // Children: the trunk forks into leaders at its top and sends a few limbs out on
            // the way; branches grow side shoots along their outer part.
            int leaders = level == 0 ? 2 + (_rng.Chance(0.4f) ? 1 : 0) : 0;
            int children = leaders + _rng.Range(s_minChildren[level], s_maxChildren[level] + 1) - (level == 0 ? 2 : 0);
            float azimuth = _rng.NextFloat() * 360f;
            for (int c = 0; c < children; c++)
            {
                bool leader = c < leaders;
                float t = leader ? 1f : Mathf.Lerp(level == 0 ? 0.55f : 0.3f, 0.95f, _rng.NextFloat());
                int ring = Mathf.Clamp(Mathf.RoundToInt(t * rings), 1, rings);
                Vector3 axis = tangents[ring];
                azimuth += leader ? 360f / leaders + RandomSigned() * 25f : 137.5f + RandomSigned() * 20f;
                Vector3 reference = Mathf.Abs(axis.y) < 0.95f ? Vector3.up : Vector3.right;
                Vector3 outward = Quaternion.AngleAxis(azimuth, axis) * Vector3.Cross(axis, reference).normalized;
                float spread = leader ? RandomRange(18f, 34f) : RandomRange(32f, 62f);
                Vector3 childDirection = Vector3.Slerp(axis, outward, spread / 90f).normalized;

                float childLength = leader
                    ? _height * RandomRange(0.42f, 0.55f)
                    : length * RandomRange(0.45f, 0.72f) * Mathf.Lerp(1f, 0.6f, t);
                if (level == 0 && !leader)
                {
                    childLength = _height * RandomRange(0.25f, 0.38f);
                }

                float childRadius = radii[ring] * (leader ? RandomRange(0.62f, 0.78f) : RandomRange(0.45f, 0.62f));
                if (childRadius < 0.006f)
                {
                    continue;
                }

                // Start inside the parent, so the joint is closed.
                Vector3 childStart = points[ring] - axis * (radii[ring] * 0.5f);
                Grow(level + 1, childStart, childDirection, childLength, childRadius, travelled);
            }
        }

        // 0..1..0 in each unit, so a texture mirrors instead of jumping at its edge.
        private static float Mirror(float x)
        {
            float f = Mathf.Repeat(x, 2f);
            return f <= 1f ? f : 2f - f;
        }

        private float RandomSigned()
        {
            return _rng.NextFloat() * 2f - 1f;
        }

        private float RandomRange(float min, float max)
        {
            return Mathf.Lerp(min, max, _rng.NextFloat());
        }
    }
}
