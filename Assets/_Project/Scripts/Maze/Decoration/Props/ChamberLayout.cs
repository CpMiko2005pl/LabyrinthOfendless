using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The open floor of one chamber as the dressing sees it: its rectangle, its doors and the
    /// places that must stay clear of solid props. Region metres, (x, z) as a Vector2.
    /// </summary>
    public sealed class ChamberLayout
    {
        /// <summary>Clear ground around every door, metres.</summary>
        public const float DoorClearance = 1.5f;

        /// <summary>Clear ground around the start, the gate and every loot and enemy spawn node, metres.</summary>
        public const float PointClearance = 1.5f;

        /// <summary>Width of the clear lane along the main route and from every door to the middle, metres.</summary>
        public const float LaneWidth = 1.5f;

        /// <summary>How far into the chamber the clear ground in front of a door reaches, metres.</summary>
        public const float DoorDepth = 3f;

        private readonly List<Opening> _doors = new List<Opening>(4);
        private readonly List<Zone> _zones = new List<Zone>(24);

        /// <summary>A door on the edge of the floor rectangle.</summary>
        public readonly struct Opening
        {
            public Opening(Vector2 edge, Vector2 inward)
            {
                Edge = edge;
                Inward = inward;
            }

            /// <summary>Middle of the opening on the edge of the floor.</summary>
            public Vector2 Edge { get; }

            /// <summary>Unit direction into the chamber.</summary>
            public Vector2 Inward { get; }

            /// <summary>Unit direction along the wall.</summary>
            public Vector2 Along => new Vector2(-Inward.y, Inward.x);
        }

        /// <summary>A capsule (a point when both ends are equal) that solid props must keep out of.</summary>
        public readonly struct Zone
        {
            public Zone(Vector2 from, Vector2 to, float radius)
            {
                From = from;
                To = to;
                Radius = radius;
            }

            public Vector2 From { get; }

            public Vector2 To { get; }

            public float Radius { get; }
        }

        public ChamberLayout(RegionData region, Chamber chamber)
        {
            Chamber = chamber;
            Vector3 min = chamber.WorldMin;
            Vector3 max = chamber.WorldMax;
            Min = new Vector2(min.x, min.z);
            Max = new Vector2(max.x, max.z);

            for (int i = 0; i < chamber.Doors.Count; i++)
            {
                MazeDoor door = chamber.Doors[i];
                Vector3 inside = region.GetNodeCenter(door.InsideNode);
                Vector3 outward = MazeDirections.ToVector3(door.Direction);
                var inward = new Vector2(-outward.x, -outward.z);
                // The opening lies where the inside cell meets the wall strip.
                Vector2 edge = new Vector2(inside.x, inside.z) - inward * (MazeMetrics.CellSize * 0.5f);
                var opening = new Opening(edge, inward);
                _doors.Add(opening);

                _zones.Add(new Zone(edge - opening.Along * (MazeMetrics.CellSize * 0.5f), edge + opening.Along * (MazeMetrics.CellSize * 0.5f), DoorClearance));
                _zones.Add(new Zone(edge, edge + inward * DoorDepth, DoorClearance));
                _zones.Add(new Zone(edge, Center, LaneWidth * 0.5f));
            }

            Rect reach = Rect.MinMaxRect(Min.x - 3f, Min.y - 3f, Max.x + 3f, Max.y + 3f);
            AddPoint(region, region.StartNode, reach);
            AddPoint(region, region.GateNode, reach);
            for (int i = 0; i < region.LootNodes.Count; i++)
            {
                AddPoint(region, region.LootNodes[i], reach);
            }

            for (int i = 0; i < region.EnemySpawnNodes.Count; i++)
            {
                AddPoint(region, region.EnemySpawnNodes[i], reach);
            }

            IReadOnlyList<Vector2Int> route = region.MainRoute;
            for (int i = 0; i + 1 < route.Count; i++)
            {
                if (chamber.Contains(route[i]) || chamber.Contains(route[i + 1]))
                {
                    Vector3 a = region.GetNodeCenter(route[i]);
                    Vector3 b = region.GetNodeCenter(route[i + 1]);
                    _zones.Add(new Zone(new Vector2(a.x, a.z), new Vector2(b.x, b.z), LaneWidth * 0.5f));
                }
            }
        }

        public Chamber Chamber { get; }

        /// <summary>Lower corner of the open floor.</summary>
        public Vector2 Min { get; }

        public Vector2 Max { get; }

        public Vector2 Center => (Min + Max) * 0.5f;

        public Vector2 Size => Max - Min;

        public float Perimeter => 2f * (Size.x + Size.y);

        public float Area => Size.x * Size.y;

        public IReadOnlyList<Opening> Doors => _doors;

        public IReadOnlyList<Zone> Zones => _zones;

        /// <summary>True when a footprint keeps the required distance from every zone.</summary>
        public bool IsClear(in PropFootprint footprint, float margin = 0.05f)
        {
            Vector2 center = footprint.Center;
            float reach = footprint.BoundingRadius;
            for (int i = 0; i < _zones.Count; i++)
            {
                Zone zone = _zones[i];
                float limit = zone.Radius + margin;

                // Cheap rejection first: far from the capsule even with the whole footprint.
                if (PropFootprint.PointToSegment(center, zone.From, zone.To) - reach >= limit)
                {
                    continue;
                }

                if (footprint.DistanceTo(zone.From, zone.To) < limit)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Distance from a point to the nearest edge of the floor rectangle.</summary>
        public float EdgeDistance(Vector2 point)
        {
            return Mathf.Min(Mathf.Min(point.x - Min.x, Max.x - point.x), Mathf.Min(point.y - Min.y, Max.y - point.y));
        }

        /// <summary>
        /// A point on the edge of the floor, drawn evenly along the whole perimeter, with the
        /// directions into the chamber and along the wall.
        /// </summary>
        public Vector2 PointOnEdge(float t, out Vector2 inward, out Vector2 along)
        {
            float w = Size.x;
            float h = Size.y;
            t = Mathf.Repeat(t, 1f) * (2f * w + 2f * h);
            if (t < w)
            {
                inward = new Vector2(0f, 1f);
                along = new Vector2(1f, 0f);
                return new Vector2(Min.x + t, Min.y);
            }

            t -= w;
            if (t < h)
            {
                inward = new Vector2(-1f, 0f);
                along = new Vector2(0f, 1f);
                return new Vector2(Max.x, Min.y + t);
            }

            t -= h;
            if (t < w)
            {
                inward = new Vector2(0f, -1f);
                along = new Vector2(-1f, 0f);
                return new Vector2(Max.x - t, Max.y);
            }

            t -= w;
            inward = new Vector2(1f, 0f);
            along = new Vector2(0f, -1f);
            return new Vector2(Min.x, Max.y - t);
        }

        private void AddPoint(RegionData region, Vector2Int node, Rect reach)
        {
            Vector3 centre = region.GetNodeCenter(node);
            var point = new Vector2(centre.x, centre.z);
            if (reach.Contains(point))
            {
                _zones.Add(new Zone(point, point, PointClearance));
            }
        }
    }
}
