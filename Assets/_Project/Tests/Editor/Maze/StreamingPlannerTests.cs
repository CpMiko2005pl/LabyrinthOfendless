using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// Checks which fragments of the endless world the streaming wants for a viewer at a given
    /// place looking a given way, and in which order it builds them.
    /// </summary>
    public sealed class StreamingPlannerTests
    {
        private const float Radius = 192f;

        private static readonly StreamingPlanner.Grid s_grid = new StreamingPlanner.Grid(64, 64);

        private static List<FragmentKey> Wanted(StreamingPlanner.Viewer viewer, float radius = Radius)
        {
            var wanted = new List<FragmentKey>();
            StreamingPlanner.CollectWanted(s_grid, viewer, radius, wanted);
            return wanted;
        }

        private static FragmentKey Key(int rx, int ry, int fx, int fy)
        {
            return new FragmentKey(new Vector2Int(rx, ry), new Vector2Int(fx, fy));
        }

        [Test]
        public void TheGrid_MatchesTheRegionSize()
        {
            Assert.That(s_grid.PitchX, Is.EqualTo(384f));
            Assert.That(s_grid.FragmentsX, Is.EqualTo(8));
            Assert.That(s_grid.FragmentWidth(7), Is.EqualTo(MazeMetrics.FragmentSize));

            var odd = new StreamingPlanner.Grid(20, 12);
            Assert.That(odd.FragmentsX, Is.EqualTo(3));
            Assert.That(odd.FragmentWidth(2), Is.EqualTo(24f), "the last fragment of a region may be narrower");
            Assert.That(odd.FragmentDepth(1), Is.EqualTo(24f));
        }

        [Test]
        public void Wanted_IsExactlyWhatLiesWithinTheRadius()
        {
            var viewer = new StreamingPlanner.Viewer(Vector2Int.zero, new Vector2(200f, 170f), Vector2.up);
            List<FragmentKey> wanted = Wanted(viewer);
            var set = new HashSet<FragmentKey>(wanted);
            Assert.That(set.Count, Is.EqualTo(wanted.Count), "no fragment is listed twice");

            for (int ry = -2; ry <= 2; ry++)
            {
                for (int rx = -2; rx <= 2; rx++)
                {
                    for (int fy = 0; fy < 8; fy++)
                    {
                        for (int fx = 0; fx < 8; fx++)
                        {
                            FragmentKey key = Key(rx, ry, fx, fy);

                            // Distance from the viewer to the fragment's square, worked out by hand.
                            float minX = rx * 384f + fx * 48f;
                            float minZ = ry * 384f + fy * 48f;
                            float dx = Mathf.Max(Mathf.Max(minX - 200f, 200f - (minX + 48f)), 0f);
                            float dz = Mathf.Max(Mathf.Max(minZ - 170f, 170f - (minZ + 48f)), 0f);
                            bool near = Mathf.Sqrt(dx * dx + dz * dz) <= Radius;
                            Assert.That(set.Contains(key), Is.EqualTo(near), key.ToString());
                        }
                    }
                }
            }

            Assert.That(wanted[0], Is.EqualTo(Key(0, 0, 4, 3)), "the fragment the viewer stands in comes first");
        }

        [Test]
        public void Wanted_ReachesAcrossRegionBorders()
        {
            // Just south of the north wall, near the east wall.
            var viewer = new StreamingPlanner.Viewer(Vector2Int.zero, new Vector2(370f, 380f), Vector2.up);
            var set = new HashSet<FragmentKey>(Wanted(viewer));
            Assert.That(set.Contains(Key(0, 0, 7, 7)), Is.True);
            Assert.That(set.Contains(Key(0, 1, 7, 0)), Is.True, "the region to the north");
            Assert.That(set.Contains(Key(1, 0, 0, 7)), Is.True, "the region to the east");
            Assert.That(set.Contains(Key(1, 1, 0, 0)), Is.True, "the region across the corner");
            Assert.That(set.Contains(Key(0, -1, 7, 7)), Is.False);

            var regions = new List<Vector2Int>();
            StreamingPlanner.CollectRegions(s_grid, viewer, Radius, regions);
            Assert.That(regions, Is.EquivalentTo(new[] { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) }));
        }

        [Test]
        public void TheSamePlace_WantsTheSameFragments_WhicheverRegionItIsMeasuredFrom()
        {
            var fromHome = new StreamingPlanner.Viewer(new Vector2Int(5, -3), new Vector2(100f, 384f + 30f), Vector2.right);
            var fromNorth = new StreamingPlanner.Viewer(new Vector2Int(5, -2), new Vector2(100f, 30f), Vector2.right);
            List<FragmentKey> a = Wanted(fromHome);
            List<FragmentKey> b = Wanted(fromNorth);
            Assert.That(b, Is.EqualTo(a), "same fragments in the same order");
            Assert.That(a[0], Is.EqualTo(Key(5, -2, 2, 0)));
        }

        [Test]
        public void Order_IsNearestFirst_WithThoseAheadOfTheCameraPreferred()
        {
            // In the middle of a fragment, so the four neighbours are equally far.
            var local = new Vector2(4 * 48f + 24f, 4 * 48f + 24f);
            var looksNorth = new StreamingPlanner.Viewer(Vector2Int.zero, local, Vector2.up);
            List<FragmentKey> wanted = Wanted(looksNorth);

            Assert.That(wanted[0], Is.EqualTo(Key(0, 0, 4, 4)));
            Assert.That(wanted[1], Is.EqualTo(Key(0, 0, 4, 5)), "the fragment straight ahead is the first of the neighbours");
            Assert.That(wanted.IndexOf(Key(0, 0, 4, 3)), Is.GreaterThan(wanted.IndexOf(Key(0, 0, 3, 4))), "the one behind comes after those at the sides");
            Assert.That(wanted.IndexOf(Key(0, 0, 4, 6)), Is.LessThan(wanted.IndexOf(Key(0, 0, 4, 2))), "of two equally far, the one ahead comes first");
            Assert.That(StreamingPlanner.Priority(s_grid, looksNorth, Key(0, 0, 4, 6)), Is.EqualTo(StreamingPlanner.Priority(s_grid, looksNorth, Key(0, 0, 4, 3))).Within(0.001f),
                "one fragment further ahead counts like one nearer behind");

            // Never out of order by more than the bonus given to what lies ahead.
            float previous = float.MinValue;
            foreach (FragmentKey key in wanted)
            {
                float priority = StreamingPlanner.Priority(s_grid, looksNorth, key);
                Assert.That(priority, Is.GreaterThanOrEqualTo(previous));
                Assert.That(priority, Is.InRange(
                    StreamingPlanner.Distance(s_grid, looksNorth, key) - StreamingPlanner.AheadBonus,
                    StreamingPlanner.Distance(s_grid, looksNorth, key)));
                previous = priority;
            }

            // Turning round turns the order round.
            var looksSouth = new StreamingPlanner.Viewer(Vector2Int.zero, local, Vector2.down);
            List<FragmentKey> turned = Wanted(looksSouth);
            Assert.That(turned[1], Is.EqualTo(Key(0, 0, 4, 3)));
            Assert.That(new HashSet<FragmentKey>(turned).SetEquals(wanted), Is.True, "looking another way changes the order, not the set");

            // Without a direction the order is by distance alone and still always the same.
            var noDirection = new StreamingPlanner.Viewer(Vector2Int.zero, local, Vector2.zero);
            Assert.That(Wanted(noDirection), Is.EqualTo(Wanted(noDirection)));
        }
    }
}
