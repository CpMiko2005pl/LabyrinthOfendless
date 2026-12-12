using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The patch of ground a prop covers, seen from above: a rectangle turned about the
    /// vertical axis, in region metres (x, z).
    /// </summary>
    public readonly struct PropFootprint
    {
        public PropFootprint(Vector2 center, Vector2 axis, float halfLength, float halfWidth)
        {
            Center = center;
            Axis = axis.sqrMagnitude > 1e-8f ? axis.normalized : Vector2.right;
            HalfLength = Mathf.Max(0f, halfLength);
            HalfWidth = Mathf.Max(0f, halfWidth);
        }

        public Vector2 Center { get; }

        /// <summary>Unit direction of the long side.</summary>
        public Vector2 Axis { get; }

        public float HalfLength { get; }

        public float HalfWidth { get; }

        public Vector2 Side => new Vector2(-Axis.y, Axis.x);

        /// <summary>Radius of the circle around the whole rectangle.</summary>
        public float BoundingRadius => Mathf.Sqrt(HalfLength * HalfLength + HalfWidth * HalfWidth);

        /// <summary>
        /// The footprint of a box of the given size (x along its local x, z along its local z)
        /// standing at <paramref name="center"/>, turned by <paramref name="rotation"/>. A tilted
        /// box covers more ground; the corners of its projection are enclosed.
        /// </summary>
        public static PropFootprint FromBox(Vector3 center, Quaternion rotation, Vector3 size)
        {
            Vector3 half = size * 0.5f;
            Vector3 right = rotation * Vector3.right;
            Vector3 forward = rotation * Vector3.forward;

            // The long horizontal direction of the box decides the frame.
            Vector2 axis = new Vector2(right.x, right.z) * size.x;
            Vector2 other = new Vector2(forward.x, forward.z) * size.z;
            if (other.sqrMagnitude > axis.sqrMagnitude)
            {
                axis = other;
            }

            if (axis.sqrMagnitude < 1e-8f)
            {
                axis = Vector2.right;
            }

            axis.Normalize();
            var side = new Vector2(-axis.y, axis.x);

            float minA = float.MaxValue;
            float maxA = float.MinValue;
            float minS = float.MaxValue;
            float maxS = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var local = new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                Vector3 world = rotation * local;
                var flat = new Vector2(world.x, world.z);
                float a = Vector2.Dot(flat, axis);
                float s = Vector2.Dot(flat, side);
                minA = Mathf.Min(minA, a);
                maxA = Mathf.Max(maxA, a);
                minS = Mathf.Min(minS, s);
                maxS = Mathf.Max(maxS, s);
            }

            var middle = new Vector2(center.x, center.z) + axis * ((minA + maxA) * 0.5f) + side * ((minS + maxS) * 0.5f);
            return new PropFootprint(middle, axis, (maxA - minA) * 0.5f, (maxS - minS) * 0.5f);
        }

        /// <summary>The four corners, counter-clockwise.</summary>
        public void GetCorners(Vector2[] corners)
        {
            Vector2 a = Axis * HalfLength;
            Vector2 s = Side * HalfWidth;
            corners[0] = Center - a - s;
            corners[1] = Center + a - s;
            corners[2] = Center + a + s;
            corners[3] = Center - a + s;
        }

        /// <summary>Distance from a point to the rectangle; 0 inside.</summary>
        public float DistanceTo(Vector2 point)
        {
            Vector2 d = point - Center;
            float a = Mathf.Max(0f, Mathf.Abs(Vector2.Dot(d, Axis)) - HalfLength);
            float s = Mathf.Max(0f, Mathf.Abs(Vector2.Dot(d, Side)) - HalfWidth);
            return Mathf.Sqrt(a * a + s * s);
        }

        /// <summary>Distance from a segment to the rectangle; 0 when they touch.</summary>
        public float DistanceTo(Vector2 from, Vector2 to)
        {
            // In the rectangle's own frame the rectangle is [-L, L] x [-W, W].
            Vector2 p = from - Center;
            Vector2 q = to - Center;
            var a = new Vector2(Vector2.Dot(p, Axis), Vector2.Dot(p, Side));
            var b = new Vector2(Vector2.Dot(q, Axis), Vector2.Dot(q, Side));
            if (Clips(a, b, HalfLength, HalfWidth))
            {
                return 0f;
            }

            // Two shapes that do not touch are closest at a corner of one of them.
            float best = Mathf.Min(DistanceTo(from), DistanceTo(to));
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector2((i & 1) == 0 ? -HalfLength : HalfLength, (i & 2) == 0 ? -HalfWidth : HalfWidth);
                best = Mathf.Min(best, PointToSegment(corner, a, b));
            }

            return best;
        }

        /// <summary>Distance from a point to a segment.</summary>
        public static float PointToSegment(Vector2 point, Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            float lengthSquared = d.sqrMagnitude;
            float t = lengthSquared > 1e-12f ? Mathf.Clamp01(Vector2.Dot(point - from, d) / lengthSquared) : 0f;
            return Vector2.Distance(point, from + d * t);
        }

        // Liang-Barsky: does the segment a-b pass through the box [-hx, hx] x [-hy, hy]?
        private static bool Clips(Vector2 a, Vector2 b, float hx, float hy)
        {
            float t0 = 0f;
            float t1 = 1f;
            Vector2 d = b - a;
            return Clip(-d.x, a.x + hx, ref t0, ref t1) && Clip(d.x, hx - a.x, ref t0, ref t1)
                && Clip(-d.y, a.y + hy, ref t0, ref t1) && Clip(d.y, hy - a.y, ref t0, ref t1);
        }

        private static bool Clip(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 1e-9f)
            {
                return q >= 0f;
            }

            float r = q / p;
            if (p < 0f)
            {
                if (r > t1)
                {
                    return false;
                }

                t0 = Mathf.Max(t0, r);
            }
            else
            {
                if (r < t0)
                {
                    return false;
                }

                t1 = Mathf.Min(t1, r);
            }

            return true;
        }

        /// <summary>True when the rectangles overlap, grown by <paramref name="margin"/> each.</summary>
        public bool Overlaps(in PropFootprint other, float margin = 0f)
        {
            return !Separated(this, other, Axis, margin) && !Separated(this, other, Side, margin)
                && !Separated(this, other, other.Axis, margin) && !Separated(this, other, other.Side, margin);
        }

        /// <summary>True when the whole rectangle lies inside the axis-aligned box [min, max].</summary>
        public bool IsInside(Vector2 min, Vector2 max)
        {
            float extentX = Mathf.Abs(Axis.x) * HalfLength + Mathf.Abs(Axis.y) * HalfWidth;
            float extentZ = Mathf.Abs(Axis.y) * HalfLength + Mathf.Abs(Axis.x) * HalfWidth;
            return Center.x - extentX >= min.x && Center.x + extentX <= max.x
                && Center.y - extentZ >= min.y && Center.y + extentZ <= max.y;
        }

        /// <summary>Half the size of the rectangle's axis-aligned bounds, (x, z).</summary>
        public Vector2 AxisAlignedExtents => new Vector2(
            Mathf.Abs(Axis.x) * HalfLength + Mathf.Abs(Axis.y) * HalfWidth,
            Mathf.Abs(Axis.y) * HalfLength + Mathf.Abs(Axis.x) * HalfWidth);

        private static bool Separated(in PropFootprint a, in PropFootprint b, Vector2 direction, float margin)
        {
            float distance = Mathf.Abs(Vector2.Dot(b.Center - a.Center, direction));
            return distance > a.Reach(direction) + b.Reach(direction) + 2f * margin;
        }

        private float Reach(Vector2 direction)
        {
            return Mathf.Abs(Vector2.Dot(Axis, direction)) * HalfLength + Mathf.Abs(Vector2.Dot(Side, direction)) * HalfWidth;
        }
    }
}
