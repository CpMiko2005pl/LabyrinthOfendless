using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// The way a procession walks, as a line through the centres of the maze nodes in the scene,
    /// measured in metres from its first point. Where each Cultist walks in single file and where
    /// each stands in the circle of a ritual. Moves with the world when the origin shifts.
    /// </summary>
    public sealed class ProcessionRoute
    {
        private readonly Vector3[] _points;
        private readonly float[] _distances;

        public ProcessionRoute(IReadOnlyList<Vector3> points)
        {
            int count = points != null ? points.Count : 0;
            _points = new Vector3[count];
            _distances = new float[count];
            float total = 0f;
            for (int i = 0; i < count; i++)
            {
                _points[i] = points[i];
                if (i > 0)
                {
                    total += Vector3.Distance(_points[i - 1], _points[i]);
                }

                _distances[i] = total;
            }

            Length = total;
        }

        public int Count => _points.Length;

        /// <summary>Length of the whole line, metres.</summary>
        public float Length { get; }

        public Vector3 this[int index] => _points[index];

        /// <summary>How far along the line point <paramref name="index"/> lies, metres.</summary>
        public float DistanceOf(int index) => _distances[index];

        /// <summary>The point <paramref name="distance"/> metres along the line, clamped to its ends.</summary>
        public Vector3 PointAt(float distance)
        {
            if (_points.Length == 0)
            {
                return Vector3.zero;
            }

            if (distance <= 0f || _points.Length == 1)
            {
                return _points[0];
            }

            if (distance >= Length)
            {
                return _points[_points.Length - 1];
            }

            int segment = Segment(distance);
            float start = _distances[segment];
            float span = _distances[segment + 1] - start;
            float t = span > 1e-4f ? (distance - start) / span : 0f;
            return Vector3.Lerp(_points[segment], _points[segment + 1], t);
        }

        /// <summary>The way the line runs <paramref name="distance"/> metres along it, flat and normalised.</summary>
        public Vector3 DirectionAt(float distance)
        {
            if (_points.Length < 2)
            {
                return Vector3.forward;
            }

            int segment = Segment(Mathf.Clamp(distance, 0f, Length));
            Vector3 along = _points[segment + 1] - _points[segment];
            along.y = 0f;
            return along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.forward;
        }

        /// <summary>The world has re-centred itself: the line moves with it.</summary>
        public void Shift(Vector3 offset)
        {
            for (int i = 0; i < _points.Length; i++)
            {
                _points[i] += offset;
            }
        }

        /// <summary>
        /// Where the Cultist <paramref name="slot"/> places behind the leader walks: the leader at
        /// <paramref name="leaderDistance"/>, walking toward the end when <paramref name="direction"/>
        /// is +1 and toward the start when -1, the others <paramref name="spacing"/> metres apart.
        /// </summary>
        public static float SlotDistance(float leaderDistance, int direction, int slot, float spacing, float length)
        {
            return Mathf.Clamp(leaderDistance - direction * slot * spacing, 0f, length);
        }

        /// <summary>Radius of the ritual circle for <paramref name="count"/> Cultists, metres.</summary>
        public static float RitualRadius(int count)
        {
            return 1.3f + 0.3f * Mathf.Max(1, count);
        }

        /// <summary>Where Cultist <paramref name="slot"/> of <paramref name="count"/> stands in the ritual circle round <paramref name="centre"/>.</summary>
        public static Vector3 CircleSlot(Vector3 centre, int slot, int count, float radius, float phase)
        {
            float angle = phase + slot * Mathf.PI * 2f / Mathf.Max(1, count);
            return centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
        }

        private int Segment(float distance)
        {
            int low = 0;
            int high = _points.Length - 2;
            while (low < high)
            {
                int mid = (low + high + 1) >> 1;
                if (_distances[mid] <= distance)
                {
                    low = mid;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return low;
        }
    }
}
