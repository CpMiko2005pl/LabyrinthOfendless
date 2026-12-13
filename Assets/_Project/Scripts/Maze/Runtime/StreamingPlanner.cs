using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Decides which fragments of the endless world should exist for a viewer: everything
    /// within a radius, the nearest first, with fragments ahead of the camera counted as
    /// closer than those behind it. Pure arithmetic on region and fragment coordinates, so it
    /// neither needs the regions to be generated nor suffers from large coordinates.
    /// </summary>
    public static class StreamingPlanner
    {
        /// <summary>
        /// A fragment straight ahead is built as early as one this much nearer to the viewer
        /// but straight behind, metres.
        /// </summary>
        public const float AheadBonus = MazeMetrics.FragmentSize;

        /// <summary>The shape of the world's grid: all regions have the same size.</summary>
        public readonly struct Grid
        {
            public Grid(int nodesX, int nodesY)
            {
                NodesX = nodesX;
                NodesY = nodesY;
            }

            public int NodesX { get; }

            public int NodesY { get; }

            public float PitchX => NodesX * MazeMetrics.NodePitch;

            public float PitchZ => NodesY * MazeMetrics.NodePitch;

            public int FragmentsX => (NodesX + MazeMetrics.FragmentNodes - 1) / MazeMetrics.FragmentNodes;

            public int FragmentsY => (NodesY + MazeMetrics.FragmentNodes - 1) / MazeMetrics.FragmentNodes;

            /// <summary>Extent of a fragment along X; the last one of a region may be narrower.</summary>
            public float FragmentWidth(int fragmentX)
            {
                return Mathf.Min(MazeMetrics.FragmentSize, PitchX - fragmentX * MazeMetrics.FragmentSize);
            }

            public float FragmentDepth(int fragmentY)
            {
                return Mathf.Min(MazeMetrics.FragmentSize, PitchZ - fragmentY * MazeMetrics.FragmentSize);
            }
        }

        /// <summary>Where the viewer stands: a region and a position inside it, in region space (x, z).</summary>
        public readonly struct Viewer
        {
            public Viewer(Vector2Int region, Vector2 local, Vector2 forward)
            {
                Region = region;
                Local = local;
                Forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector2.zero;
            }

            public Vector2Int Region { get; }

            public Vector2 Local { get; }

            /// <summary>Horizontal view direction (x, z), unit length, or zero when unknown.</summary>
            public Vector2 Forward { get; }
        }

        /// <summary>
        /// A viewer anywhere, from its position (x, z) relative to the corner of a known region:
        /// the region it stands in and its place inside it. Co-op uses it for the other players.
        /// </summary>
        public static Viewer Locate(in Grid grid, Vector2Int knownRegion, Vector2 localToKnown, Vector2 forward)
        {
            int dx = Mathf.FloorToInt(localToKnown.x / grid.PitchX);
            int dy = Mathf.FloorToInt(localToKnown.y / grid.PitchZ);
            return new Viewer(new Vector2Int(knownRegion.x + dx, knownRegion.y + dy),
                new Vector2(localToKnown.x - dx * grid.PitchX, localToKnown.y - dy * grid.PitchZ), forward);
        }

        /// <summary>Distance from the nearest of several viewers to a fragment (co-op); the primary alone when <paramref name="others"/> is empty.</summary>
        public static float NearestDistance(in Grid grid, in Viewer primary, IReadOnlyList<Viewer> others, FragmentKey key)
        {
            float distance = Distance(grid, primary, key);
            if (others != null)
            {
                for (int i = 0; i < others.Count; i++)
                {
                    distance = Mathf.Min(distance, Distance(grid, others[i], key));
                }
            }

            return distance;
        }

        /// <summary>Distance from the nearest of several viewers to a region.</summary>
        public static float NearestRegionDistance(in Grid grid, in Viewer primary, IReadOnlyList<Viewer> others, Vector2Int region)
        {
            float distance = RegionDistance(grid, primary, region);
            if (others != null)
            {
                for (int i = 0; i < others.Count; i++)
                {
                    distance = Mathf.Min(distance, RegionDistance(grid, others[i], region));
                }
            }

            return distance;
        }

        /// <summary>Lowest (soonest) build order of a fragment over several viewers.</summary>
        public static float NearestPriority(in Grid grid, in Viewer primary, IReadOnlyList<Viewer> others, FragmentKey key)
        {
            float priority = Priority(grid, primary, key);
            if (others != null)
            {
                for (int i = 0; i < others.Count; i++)
                {
                    priority = Mathf.Min(priority, Priority(grid, others[i], key));
                }
            }

            return priority;
        }

        /// <summary>
        /// Fills <paramref name="wanted"/> with every fragment within <paramref name="radius"/> of
        /// any viewer, each once: the primary viewer's in build order, then those only the others
        /// need. With no others this is exactly <see cref="CollectWanted"/>.
        /// </summary>
        public static void CollectWantedByAll(in Grid grid, in Viewer primary, IReadOnlyList<Viewer> others, float radius,
            List<FragmentKey> wanted, List<FragmentKey> scratch, HashSet<FragmentKey> seen)
        {
            CollectWanted(grid, primary, radius, wanted);
            if (others == null || others.Count == 0)
            {
                return;
            }

            seen.Clear();
            for (int i = 0; i < wanted.Count; i++)
            {
                seen.Add(wanted[i]);
            }

            for (int o = 0; o < others.Count; o++)
            {
                CollectWanted(grid, others[o], radius, scratch);
                for (int i = 0; i < scratch.Count; i++)
                {
                    if (seen.Add(scratch[i]))
                    {
                        wanted.Add(scratch[i]);
                    }
                }
            }
        }

        /// <summary>
        /// Position of a fragment's minimum corner relative to the viewer's region corner, metres.
        /// </summary>
        public static Vector2 FragmentMin(in Grid grid, in Viewer viewer, FragmentKey key)
        {
            return new Vector2(
                (key.Region.x - viewer.Region.x) * grid.PitchX + key.Fragment.x * MazeMetrics.FragmentSize,
                (key.Region.y - viewer.Region.y) * grid.PitchZ + key.Fragment.y * MazeMetrics.FragmentSize);
        }

        /// <summary>Distance from the viewer to the nearest point of a fragment; zero inside it.</summary>
        public static float Distance(in Grid grid, in Viewer viewer, FragmentKey key)
        {
            Vector2 min = FragmentMin(grid, viewer, key);
            float dx = Mathf.Max(Mathf.Max(min.x - viewer.Local.x, viewer.Local.x - (min.x + grid.FragmentWidth(key.Fragment.x))), 0f);
            float dz = Mathf.Max(Mathf.Max(min.y - viewer.Local.y, viewer.Local.y - (min.y + grid.FragmentDepth(key.Fragment.y))), 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Distance from the viewer to the nearest point of a region; zero inside it.</summary>
        public static float RegionDistance(in Grid grid, in Viewer viewer, Vector2Int region)
        {
            int rx = region.x - viewer.Region.x;
            int ry = region.y - viewer.Region.y;
            float dx = Mathf.Max(Mathf.Max(rx * grid.PitchX - viewer.Local.x, viewer.Local.x - (rx + 1) * grid.PitchX), 0f);
            float dz = Mathf.Max(Mathf.Max(ry * grid.PitchZ - viewer.Local.y, viewer.Local.y - (ry + 1) * grid.PitchZ), 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Build order of a fragment: lower comes first. The distance to the fragment, less
        /// <see cref="AheadBonus"/> for one straight ahead of the camera, half of it for one to
        /// the side and nothing for one straight behind.
        /// </summary>
        public static float Priority(in Grid grid, in Viewer viewer, FragmentKey key)
        {
            float distance = Distance(grid, viewer, key);
            if (distance <= 0f)
            {
                return -AheadBonus;
            }

            Vector2 min = FragmentMin(grid, viewer, key);
            var centre = new Vector2(min.x + grid.FragmentWidth(key.Fragment.x) * 0.5f, min.y + grid.FragmentDepth(key.Fragment.y) * 0.5f);
            Vector2 toCentre = centre - viewer.Local;
            float length = toCentre.magnitude;
            // 1 straight ahead, 0.5 to the side, 0 straight behind.
            float ahead = length > 1e-4f ? 0.5f + 0.5f * Vector2.Dot(toCentre / length, viewer.Forward) : 0.5f;
            return distance - AheadBonus * ahead;
        }

        /// <summary>
        /// Fills <paramref name="wanted"/> with every fragment within <paramref name="radius"/>
        /// metres of the viewer, in build order.
        /// </summary>
        public static void CollectWanted(in Grid grid, in Viewer viewer, float radius, List<FragmentKey> wanted)
        {
            wanted.Clear();
            int regionMinX = Mathf.FloorToInt((viewer.Local.x - radius) / grid.PitchX);
            int regionMaxX = Mathf.FloorToInt((viewer.Local.x + radius) / grid.PitchX);
            int regionMinY = Mathf.FloorToInt((viewer.Local.y - radius) / grid.PitchZ);
            int regionMaxY = Mathf.FloorToInt((viewer.Local.y + radius) / grid.PitchZ);

            for (int ry = regionMinY; ry <= regionMaxY; ry++)
            {
                for (int rx = regionMinX; rx <= regionMaxX; rx++)
                {
                    var region = new Vector2Int(viewer.Region.x + rx, viewer.Region.y + ry);
                    for (int fy = 0; fy < grid.FragmentsY; fy++)
                    {
                        for (int fx = 0; fx < grid.FragmentsX; fx++)
                        {
                            var key = new FragmentKey(region, new Vector2Int(fx, fy));
                            if (Distance(grid, viewer, key) <= radius)
                            {
                                wanted.Add(key);
                            }
                        }
                    }
                }
            }

            Sort(grid, viewer, wanted);
        }

        /// <summary>Fills <paramref name="regions"/> with every region that comes within <paramref name="radius"/> metres of the viewer.</summary>
        public static void CollectRegions(in Grid grid, in Viewer viewer, float radius, List<Vector2Int> regions)
        {
            regions.Clear();
            int regionMinX = Mathf.FloorToInt((viewer.Local.x - radius) / grid.PitchX);
            int regionMaxX = Mathf.FloorToInt((viewer.Local.x + radius) / grid.PitchX);
            int regionMinY = Mathf.FloorToInt((viewer.Local.y - radius) / grid.PitchZ);
            int regionMaxY = Mathf.FloorToInt((viewer.Local.y + radius) / grid.PitchZ);
            for (int ry = regionMinY; ry <= regionMaxY; ry++)
            {
                for (int rx = regionMinX; rx <= regionMaxX; rx++)
                {
                    var region = new Vector2Int(viewer.Region.x + rx, viewer.Region.y + ry);
                    if (RegionDistance(grid, viewer, region) <= radius)
                    {
                        regions.Add(region);
                    }
                }
            }
        }

        /// <summary>Sorts fragments into build order; ties are broken by coordinates, so the order is always the same.</summary>
        public static void Sort(in Grid grid, in Viewer viewer, List<FragmentKey> fragments)
        {
            // Insertion sort on precomputed priorities: the lists are short and mostly sorted
            // already from one frame to the next, and no comparer delegate is allocated.
            int count = fragments.Count;
            if (s_priorities == null || s_priorities.Length < count)
            {
                s_priorities = new float[Mathf.NextPowerOfTwo(Mathf.Max(count, 64))];
            }

            float[] priorities = s_priorities;
            for (int i = 0; i < count; i++)
            {
                priorities[i] = Priority(grid, viewer, fragments[i]);
            }

            for (int i = 1; i < count; i++)
            {
                FragmentKey key = fragments[i];
                float priority = priorities[i];
                int j = i - 1;
                while (j >= 0 && (priorities[j] > priority || (priorities[j] == priority && Compare(fragments[j], key) > 0)))
                {
                    fragments[j + 1] = fragments[j];
                    priorities[j + 1] = priorities[j];
                    j--;
                }

                fragments[j + 1] = key;
                priorities[j + 1] = priority;
            }
        }

        [System.ThreadStatic]
        private static float[] s_priorities;

        private static int Compare(FragmentKey a, FragmentKey b)
        {
            if (a.Region.y != b.Region.y)
            {
                return a.Region.y.CompareTo(b.Region.y);
            }

            if (a.Region.x != b.Region.x)
            {
                return a.Region.x.CompareTo(b.Region.x);
            }

            if (a.Fragment.y != b.Fragment.y)
            {
                return a.Fragment.y.CompareTo(b.Fragment.y);
            }

            return a.Fragment.x.CompareTo(b.Fragment.x);
        }
    }
}
