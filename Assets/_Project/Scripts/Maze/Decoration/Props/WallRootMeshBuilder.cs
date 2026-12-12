using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Grows a knot of roots at a wall from a seed: roots that crawl over the ground to the
    /// wall foot and climb its face, pressed into the joints, with thinner roots splitting off
    /// sideways; and roots that burst out of the wall higher up and dive back into the ground.
    /// Every root is a tube of rings with the bark of the dead trees. The frame: x along the
    /// wall, y up, z out of the wall (the face at z = 0, the wall behind it), the origin at the
    /// wall foot in the middle of the knot.
    /// </summary>
    public sealed class WallRootMeshBuilder
    {
        // The bark sheet of dead_tree_trunk_02, as the trees use it.
        private const float BarkU0 = 0.04f;
        private const float BarkU1 = 0.96f;
        private const float BarkV0 = 0.04f;
        private const float BarkV1 = 0.86f;
        private const float BarkTile = 1.1f;

        // How deep a climbing root sits in the joints of the wall: share of its radius in front of the face.
        private const float FaceShare = 0.65f;

        private readonly List<Vector3> _vertices = new List<Vector3>(4096);
        private readonly List<Vector3> _normals = new List<Vector3>(4096);
        private readonly List<Vector2> _uvs = new List<Vector2>(4096);
        private readonly List<int> _indices = new List<int>(12288);
        private readonly List<Vector3> _path = new List<Vector3>(48);
        private readonly List<float> _radii = new List<float>(48);
        private readonly Vector3[] _forks = new Vector3[4];
        private readonly float[] _forkRadii = new float[4];
        private MazeRandom _rng;

        public int TriangleCount => _indices.Count / 3;

        /// <summary>Grows roots over a stretch of wall <paramref name="width"/> long, up to <paramref name="height"/>, reaching <paramref name="depth"/> out over the ground.</summary>
        public void BuildInto(Mesh mesh, uint seed, float width, float height, float depth)
        {
            _vertices.Clear();
            _normals.Clear();
            _uvs.Clear();
            _indices.Clear();
            _rng = new MazeRandom(unchecked((int)seed), 0x524F4F54);

            width = Mathf.Max(width, 0.6f);
            height = Mathf.Max(height, 0.6f);
            depth = Mathf.Max(depth, 0.4f);

            int climbing = Mathf.Clamp(Mathf.RoundToInt(width / 0.45f), 3, 9);
            for (int i = 0; i < climbing; i++)
            {
                float x = Mathf.Lerp(-width * 0.5f, width * 0.5f, (i + 0.2f + 0.6f * _rng.NextFloat()) / climbing);
                Climb(x, width, height, depth);
            }

            int bursting = 2 + (width > 2.2f ? 1 : 0) + (_rng.Chance(0.5f) ? 1 : 0);
            for (int i = 0; i < bursting; i++)
            {
                Burst(RandomRange(-0.4f, 0.4f) * width, height, depth);
            }

            mesh.Clear();
            mesh.indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_indices, 0, true);
            mesh.RecalculateTangents();
        }

        // A root from the ground out in front up to the wall foot and up the face.
        private void Climb(float x, float width, float height, float depth)
        {
            float radius = RandomRange(0.08f, 0.2f) * Mathf.Lerp(0.9f, 1.25f, Mathf.InverseLerp(1.5f, 4f, width));
            float reach = height * RandomRange(0.45f, 1f);
            _path.Clear();
            _radii.Clear();

            // Over the ground, half buried in the litter, toward the wall.
            float startZ = depth * RandomRange(0.55f, 1f);
            float startX = x + RandomRange(-0.35f, 0.35f);
            const int GroundRings = 5;
            for (int i = 0; i <= GroundRings; i++)
            {
                float t = i / (float)GroundRings;
                float z = Mathf.Lerp(startZ, radius * FaceShare + 0.04f, t * t * (3f - 2f * t));
                float y = Mathf.Lerp(-radius * 0.9f, radius * 0.4f, Mathf.Sqrt(t)) + Mathf.Sin(t * 9f + x) * 0.02f;
                _path.Add(new Vector3(Mathf.Lerp(startX, x, t), y, z));
                _radii.Add(radius * Mathf.Lerp(1.15f, 1f, t));
            }

            // Up the face, wandering along the joints and thinning.
            int rings = Mathf.Max(3, Mathf.RoundToInt(reach / 0.26f));
            float px = x;
            float drift = RandomRange(-0.5f, 0.5f);
            int forks = 0;
            for (int i = 1; i <= rings; i++)
            {
                float t = i / (float)rings;
                drift = Mathf.Clamp(drift + RandomRange(-0.45f, 0.45f), -0.8f, 0.8f);
                px = Mathf.Clamp(px + drift * 0.12f, -width * 0.5f - 0.2f, width * 0.5f + 0.2f);
                float r = radius * Mathf.Lerp(1f, 0.2f, Mathf.Pow(t, 0.8f));
                var point = new Vector3(px, radius * 0.4f + reach * t, r * FaceShare);
                _path.Add(point);
                _radii.Add(r);
                if (forks < _forks.Length && i > 1 && i < rings - 1 && _rng.Chance(0.55f))
                {
                    _forks[forks] = point;
                    _forkRadii[forks] = r;
                    forks++;
                }
            }

            float v = Tube(6, 0f);

            // Thinner roots splitting off sideways and up over the face.
            for (int f = 0; f < forks; f++)
            {
                Vector3 from = _forks[f];
                float r = _forkRadii[f] * RandomRange(0.45f, 0.65f);
                float side = _rng.Chance(0.5f) ? 1f : -1f;
                float length = RandomRange(0.7f, 1.7f);
                _path.Clear();
                _radii.Clear();
                const int ForkRings = 6;
                float climb = RandomRange(0.05f, 0.7f);
                for (int i = 0; i <= ForkRings; i++)
                {
                    float t = i / (float)ForkRings;
                    float rt = r * Mathf.Lerp(1f, 0.25f, t);
                    _path.Add(new Vector3(from.x + side * length * t, from.y + length * climb * t + Mathf.Sin(t * 6f) * 0.03f, rt * FaceShare));
                    _radii.Add(rt);
                }

                Tube(4, v);
            }

            // A side root spreading over the ground from where this one comes out of it.
            if (_rng.Chance(0.55f))
            {
                float r = radius * RandomRange(0.45f, 0.6f);
                float side = _rng.Chance(0.5f) ? 1f : -1f;
                float length = RandomRange(0.6f, 1.4f);
                _path.Clear();
                _radii.Clear();
                const int SideRings = 5;
                for (int i = 0; i <= SideRings; i++)
                {
                    float t = i / (float)SideRings;
                    float rt = r * Mathf.Lerp(1f, 0.35f, t);
                    float lift = Mathf.Sin(t * Mathf.PI) * rt * 0.6f - rt * 0.5f;
                    _path.Add(new Vector3(startX + side * length * t, lift, startZ * Mathf.Lerp(0.8f, 0.4f, t) + 0.1f));
                    _radii.Add(rt);
                }

                Tube(4, 0f);
            }
        }

        // A root that bursts out of a joint of the wall and arches down into the ground.
        private void Burst(float x, float height, float depth)
        {
            float radius = RandomRange(0.12f, 0.24f);
            float exit = RandomRange(0.6f, Mathf.Max(0.7f, height * 0.6f));
            float landZ = depth * RandomRange(0.5f, 0.95f);
            float dx = RandomRange(0.5f, 1.2f) * (_rng.Chance(0.5f) ? 1f : -1f);
            var p0 = new Vector3(x, exit + 0.15f, -0.35f);
            var p1 = new Vector3(x + dx * 0.3f, exit, landZ * 0.55f);
            var p2 = new Vector3(x + dx * 0.8f, exit * 0.35f, landZ * 0.95f);
            var p3 = new Vector3(x + dx, -radius * 1.2f, landZ);

            _path.Clear();
            _radii.Clear();
            const int Rings = 11;
            for (int i = 0; i <= Rings; i++)
            {
                float t = i / (float)Rings;
                float u = 1f - t;
                Vector3 point = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                _path.Add(point);
                _radii.Add(radius * Mathf.Lerp(1.1f, 0.55f, t));
            }

            Tube(6, 0f);
        }

        // A tube along the path in _path / _radii; returns the bark distance at its end.
        private float Tube(int sides, float vOffset)
        {
            int rings = _path.Count - 1;
            if (rings < 1)
            {
                return vOffset;
            }

            Vector3 firstAxis = (_path[1] - _path[0]).normalized;
            Vector3 side = Vector3.Cross(firstAxis, Mathf.Abs(firstAxis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            int first = _vertices.Count;
            float travelled = vOffset;
            float wraps = Mathf.Max(1f, Mathf.Round(2f * Mathf.PI * _radii[0] / (BarkTile * 0.5f)));
            for (int i = 0; i <= rings; i++)
            {
                if (i > 0)
                {
                    travelled += Vector3.Distance(_path[i], _path[i - 1]);
                }

                Vector3 forward = i < rings ? _path[i + 1] - _path[i] : _path[i] - _path[i - 1];
                Vector3 back = i > 0 ? _path[i] - _path[i - 1] : forward;
                Vector3 axis = (forward.normalized + back.normalized).normalized;
                side = Vector3.Normalize(side - axis * Vector3.Dot(side, axis));
                Vector3 up = Vector3.Cross(axis, side);
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s / (float)sides * Mathf.PI * 2f;
                    Vector3 normal = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    _vertices.Add(_path[i] + normal * _radii[i]);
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

            return travelled;
        }

        private static float Mirror(float x)
        {
            float f = Mathf.Repeat(x, 2f);
            return f <= 1f ? f : 2f - f;
        }

        private float RandomRange(float min, float max)
        {
            return Mathf.Lerp(min, max, _rng.NextFloat());
        }
    }
}
