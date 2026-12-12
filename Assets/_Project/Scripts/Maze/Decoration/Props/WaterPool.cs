using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The sheet of water in a cistern: a rectangle with rounded corners and a ragged shore,
    /// in region metres. <see cref="ShoreDistance"/> describes the exact shape; the water mesh
    /// and the tests both read it.
    /// </summary>
    public sealed class WaterPool
    {
        /// <summary>Height of the surface above the floor, metres.</summary>
        public const float SurfaceHeight = 0.05f;

        /// <summary>How far the shore wanders in and out of the rounded rectangle, metres.</summary>
        public const float ShoreWander = 0.7f;

        public WaterPool(int chamber, Vector2 min, Vector2 max, float cornerRadius, int seed)
        {
            Chamber = chamber;
            Min = min;
            Max = max;
            CornerRadius = Mathf.Min(cornerRadius, Mathf.Min(max.x - min.x, max.y - min.y) * 0.5f);
            Seed = seed;
        }

        /// <summary>
        /// The pool of a cistern, decided by the chamber alone so the vegetation can keep out
        /// of it without the rest of the dressing; null for any other chamber or one too small.
        /// </summary>
        public static WaterPool ForChamber(Generation.RegionData region, Generation.Chamber chamber)
        {
            if (chamber.Kind != Generation.ChamberKind.Cistern)
            {
                return null;
            }

            var min = new Vector2(chamber.WorldMin.x, chamber.WorldMin.z);
            var max = new Vector2(chamber.WorldMax.x, chamber.WorldMax.z);
            Vector2 size = max - min;
            float inset = Mathf.Min(size.x, size.y) > 14f ? 2.4f : 1.6f;
            min += new Vector2(inset, inset);
            max -= new Vector2(inset, inset);
            if (max.x - min.x <= 3f || max.y - min.y <= 3f)
            {
                return null;
            }

            float corner = Mathf.Min(4f, Mathf.Min(max.x - min.x, max.y - min.y) * 0.35f);
            return new WaterPool(chamber.Index, min, max, corner, Generation.MazeHash.Combine(region.Seed, 0x504F4F4C + chamber.Index));
        }

        public int Chamber { get; }

        /// <summary>Lower corner of the rectangle the pool is drawn in.</summary>
        public Vector2 Min { get; }

        public Vector2 Max { get; }

        public float CornerRadius { get; }

        public int Seed { get; }

        public Vector2 Center => (Min + Max) * 0.5f;

        /// <summary>
        /// Signed distance from a point to the shore: positive inside the water, metres. The
        /// shore wanders by up to <see cref="ShoreWander"/> with a slow noise.
        /// </summary>
        public float ShoreDistance(Vector2 point)
        {
            Vector2 half = (Max - Min) * 0.5f;
            Vector2 local = point - Center;
            Vector2 q = new Vector2(Mathf.Abs(local.x), Mathf.Abs(local.y)) - half + new Vector2(CornerRadius, CornerRadius);
            float outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - CornerRadius;
            float wander = (Generation.MazeHash.Fractal2(Seed, point.x * 0.18f, point.y * 0.18f, 2) - 0.5f) * 2f * ShoreWander;
            return -outside + wander;
        }
    }
}
