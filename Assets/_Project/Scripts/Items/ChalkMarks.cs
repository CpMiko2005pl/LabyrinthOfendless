using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    /// <summary>One chalk mark on a wall (DESIGN 4.3).</summary>
    [Serializable]
    public struct ChalkMark
    {
        /// <summary>Absolute position (scene position + WorldOrigin.Offset), a few millimetres off the wall.</summary>
        public Vector3 Position;

        /// <summary>The wall's outward normal.</summary>
        public Vector3 Normal;

        /// <summary>Where the shape points, in the wall's plane.</summary>
        public Vector3 Along;

        /// <summary>Tile of the mark atlas, see <see cref="ChalkMarks.ShapeCount"/>.</summary>
        public byte Shape;

        /// <summary>Width and height of the quad, metres.</summary>
        public float Size;

        /// <summary>0..1, shifts the grain so no two marks wear the same.</summary>
        public float Seed;
    }

    /// <summary>
    /// The chalk marks of a world, kept by the region they are drawn in (the coordinates a
    /// <c>WorldSpot</c> carries) and by absolute position, so they are there again when the
    /// region comes back, wherever the origin lies. A region holds at most
    /// <see cref="MaxPerRegion"/> marks; one more wipes the oldest.
    /// </summary>
    public sealed class ChalkMarks
    {
        public const int MaxPerRegion = 100;

        /// <summary>Shapes of the atlas T_ChalkMarks, tiles 0-5 (6 and 7 are blank).</summary>
        public const int ShapeCount = 6;

        private static readonly string[] s_names = { "strzałka", "zakręt", "podwójna strzałka", "nie tędy", "krzyżyk", "byłem tu" };

        private readonly Dictionary<Vector2Int, List<ChalkMark>> _regions = new Dictionary<Vector2Int, List<ChalkMark>>();

        /// <summary>The marks of the running world.</summary>
        public static ChalkMarks World { get; private set; } = new ChalkMarks();

        /// <summary>Raised with the region whose marks changed.</summary>
        public event Action<Vector2Int> Changed;

        /// <summary>Seed of the world the marks were drawn in; marks of another world are wiped.</summary>
        public int Seed { get; private set; }

        public int Count { get; private set; }

        public IEnumerable<Vector2Int> Regions => _regions.Keys;

        public static string NameOf(int shape)
        {
            return s_names[Mathf.Clamp(shape, 0, ShapeCount - 1)];
        }

        /// <summary>Atlas UV rectangle of a shape: 4 columns, 2 rows, tile 0 top left.</summary>
        public static Rect TileRect(int shape)
        {
            int column = shape % 4;
            int row = shape / 4;
            // Two texels in from the edge of the tile, so mip maps do not bleed the neighbour in.
            const float insetU = 2f / 2048f;
            const float insetV = 2f / 1024f;
            return Rect.MinMaxRect(column * 0.25f + insetU, 1f - (row + 1) * 0.5f + insetV,
                (column + 1) * 0.25f - insetU, 1f - row * 0.5f - insetV);
        }

        public IReadOnlyList<ChalkMark> In(Vector2Int region)
        {
            return _regions.TryGetValue(region, out List<ChalkMark> marks) ? marks : Array.Empty<ChalkMark>();
        }

        /// <summary>Draws a mark; with the region full, the oldest one is wiped first.</summary>
        public void Add(Vector2Int region, ChalkMark mark)
        {
            if (!_regions.TryGetValue(region, out List<ChalkMark> marks))
            {
                marks = new List<ChalkMark>(8);
                _regions.Add(region, marks);
            }

            if (marks.Count >= MaxPerRegion)
            {
                marks.RemoveAt(0);
                Count--;
            }

            marks.Add(mark);
            Count++;
            Changed?.Invoke(region);
        }

        /// <summary>Index of the mark on the same wall within <paramref name="radius"/> of a point, or -1.</summary>
        public int FindNear(Vector2Int region, Vector3 position, Vector3 normal, float radius)
        {
            IReadOnlyList<ChalkMark> marks = In(region);
            int best = -1;
            float bestDistance = radius * radius;
            for (int i = 0; i < marks.Count; i++)
            {
                if (Vector3.Dot(marks[i].Normal, normal) < 0.9f)
                {
                    continue;
                }

                float distance = (marks[i].Position - position).sqrMagnitude;
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Turns a mark into the next shape; returns the new shape.</summary>
        public int NextShape(Vector2Int region, int index)
        {
            List<ChalkMark> marks = _regions[region];
            ChalkMark mark = marks[index];
            mark.Shape = (byte)((mark.Shape + 1) % ShapeCount);
            marks[index] = mark;
            Changed?.Invoke(region);
            return mark.Shape;
        }

        /// <summary>Keeps the marks for the world of this seed; any of another world are wiped.</summary>
        public void UseWorld(int seed)
        {
            if (seed == Seed)
            {
                return;
            }

            Clear();
            Seed = seed;
        }

        /// <summary>
        /// Wipes the marks of one region (its walls were rebuilt by the Shift) with one
        /// <see cref="Changed"/>; returns how many went. Marks of other regions are untouched.
        /// </summary>
        public int RemoveRegion(Vector2Int region)
        {
            if (!_regions.TryGetValue(region, out List<ChalkMark> list))
            {
                return 0;
            }

            int removed = list.Count;
            _regions.Remove(region);
            Count -= removed;
            Changed?.Invoke(region);
            return removed;
        }

        public void Clear()
        {
            var regions = new List<Vector2Int>(_regions.Keys);
            _regions.Clear();
            Count = 0;
            foreach (Vector2Int region in regions)
            {
                Changed?.Invoke(region);
            }
        }

        /// <summary>The direction a new mark points: left or right along the wall when the eye looks along it, else up.</summary>
        public static Vector3 PointingFor(Vector3 look, Vector3 normal)
        {
            Vector3 alongWall = Vector3.Cross(Vector3.up, normal);
            if (alongWall.sqrMagnitude < 1e-4f)
            {
                return Vector3.forward;
            }

            alongWall.Normalize();
            float sideways = Vector3.Dot(look, alongWall);
            if (Mathf.Abs(sideways) < 0.3f)
            {
                return Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            }

            return sideways > 0f ? alongWall : -alongWall;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            World = new ChalkMarks();
        }
    }
}
