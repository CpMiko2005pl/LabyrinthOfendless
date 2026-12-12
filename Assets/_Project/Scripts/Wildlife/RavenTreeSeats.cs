using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;
using UnityEngine;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>
    /// Finds where ravens can sit on a dead tree: it grows the tree again with the same builder
    /// and seed as the world does (<see cref="DeadTreeMeshBuilder"/>) and keeps points on the top
    /// of its upper branches, spaced apart. One tree costs a mesh build, so the field resolves
    /// at most one tree a frame and only for perches near the player.
    /// </summary>
    public sealed class RavenTreeSeats
    {
        /// <summary>Most seats kept per tree.</summary>
        public const int MaxSeats = 12;

        private const float MinGap = 0.42f;
        private const float MinUp = 0.62f;

        private readonly DeadTreeMeshBuilder _builder = new DeadTreeMeshBuilder();
        private readonly List<Vector3> _vertices = new List<Vector3>(4096);
        private readonly List<Vector3> _normals = new List<Vector3>(4096);
        private readonly List<Vector3> _found = new List<Vector3>(MaxSeats);
        private Mesh _mesh;

        /// <summary>Fills <see cref="RavenPerch.TreeSeats"/> (region space); an empty array when the tree has no branch to sit on.</summary>
        public void Resolve(RavenPerch perch)
        {
            if (perch.Kind != RavenPerchKind.Tree || perch.TreeSeats != null)
            {
                return;
            }

            RavenPerch.TreeShape shape = perch.Tree;
            _mesh ??= new Mesh { name = "Raven Tree Probe" };
            if (shape.Great)
            {
                _builder.BuildInto(_mesh, shape.Seed, shape.TreeHeight);
            }
            else
            {
                _builder.BuildInto(_mesh, shape.Seed, shape.TreeHeight, shape.Squeeze, shape.Lean);
            }

            _mesh.GetVertices(_vertices);
            _mesh.GetNormals(_normals);
            perch.TreeSeats = Pick(_vertices, _normals, shape, perch.Position, perch.Seed, _found);
        }

        /// <summary>
        /// Seats from a tree's vertices: upward-facing points on its upper part (above
        /// <see cref="RavenPerches.LowestSeat"/> and 45 % of the height, so the low boughs count), at least
        /// <see cref="MinGap"/> apart, taken in an order shuffled by the perch's seed.
        /// </summary>
        public static Vector3[] Pick(List<Vector3> vertices, List<Vector3> normals, RavenPerch.TreeShape shape, Vector3 foot, uint seed,
            List<Vector3> scratch)
        {
            scratch.Clear();
            int count = vertices.Count;
            if (count == 0 || normals.Count != count)
            {
                return new Vector3[0];
            }

            float low = Mathf.Max(RavenPerches.LowestSeat, shape.TreeHeight * 0.45f);
            float high = shape.TreeHeight * 0.97f;
            // Walk the vertices from a seeded start with a stride coprime to the count.
            int stride = 7919 % count == 0 ? 1 : 7919;
            int start = (int)(seed % (uint)count);
            float gap = MinGap * MinGap;
            for (int k = 0; k < count && scratch.Count < MaxSeats; k++)
            {
                int i = (int)((start + (long)k * stride) % count);
                Vector3 n = normals[i];
                Vector3 v = vertices[i];
                if (n.y < MinUp || v.y < low || v.y > high)
                {
                    continue;
                }

                Vector3 seat = foot + shape.Rotation * v;
                bool free = true;
                for (int j = 0; j < scratch.Count && free; j++)
                {
                    free = (scratch[j] - seat).sqrMagnitude >= gap;
                }

                if (free)
                {
                    scratch.Add(seat);
                }
            }

            return scratch.ToArray();
        }

        public void Dispose()
        {
            if (_mesh != null)
            {
                Object.Destroy(_mesh);
                _mesh = null;
            }
        }
    }
}
