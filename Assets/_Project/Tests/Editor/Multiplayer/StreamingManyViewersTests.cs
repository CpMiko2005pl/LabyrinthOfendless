using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Multiplayer
{
    /// <summary>
    /// The streaming plan with several players: what any of them needs is wanted once, and
    /// with one player the plan is exactly the single-player one.
    /// </summary>
    public sealed class StreamingManyViewersTests
    {
        private const float Radius = 150f;
        private static readonly StreamingPlanner.Grid Grid = new StreamingPlanner.Grid(new RegionSettings().NodesX, new RegionSettings().NodesY);

        private static StreamingPlanner.Viewer At(Vector2Int region, float x, float z)
        {
            return new StreamingPlanner.Viewer(region, new Vector2(x, z), Vector2.up);
        }

        private static List<FragmentKey> Wanted(StreamingPlanner.Viewer primary, List<StreamingPlanner.Viewer> others)
        {
            var wanted = new List<FragmentKey>();
            StreamingPlanner.CollectWantedByAll(Grid, primary, others, Radius, wanted, new List<FragmentKey>(), new HashSet<FragmentKey>());
            return wanted;
        }

        [Test]
        public void OneViewer_PlanIsTheSinglePlayerPlan()
        {
            StreamingPlanner.Viewer viewer = At(new Vector2Int(0, 0), 120f, 200f);
            var single = new List<FragmentKey>();
            StreamingPlanner.CollectWanted(Grid, viewer, Radius, single);

            CollectionAssert.AreEqual(single, Wanted(viewer, null));
            CollectionAssert.AreEqual(single, Wanted(viewer, new List<StreamingPlanner.Viewer>()));
        }

        [Test]
        public void TwoViewersFarApart_WantTheUnionWithoutDuplicates()
        {
            StreamingPlanner.Viewer host = At(new Vector2Int(0, 0), 190f, 190f);
            StreamingPlanner.Viewer guest = At(new Vector2Int(0, 3), 190f, 190f);
            var others = new List<StreamingPlanner.Viewer> { guest };
            List<FragmentKey> wanted = Wanted(host, others);

            var hostOnly = new List<FragmentKey>();
            var guestOnly = new List<FragmentKey>();
            StreamingPlanner.CollectWanted(Grid, host, Radius, hostOnly);
            StreamingPlanner.CollectWanted(Grid, guest, Radius, guestOnly);

            var unique = new HashSet<FragmentKey>(wanted);
            Assert.AreEqual(unique.Count, wanted.Count, "a fragment is wanted once even when two players need it");
            Assert.IsTrue(unique.IsSupersetOf(hostOnly));
            Assert.IsTrue(unique.IsSupersetOf(guestOnly));
            Assert.AreEqual(hostOnly.Count + guestOnly.Count - Overlap(hostOnly, guestOnly), wanted.Count);
            CollectionAssert.AreEqual(hostOnly, wanted.GetRange(0, hostOnly.Count), "the local player's fragments keep their order first");
        }

        [Test]
        public void FourViewersTogether_WantNoMoreThanOne()
        {
            StreamingPlanner.Viewer host = At(new Vector2Int(2, 5), 100f, 100f);
            var others = new List<StreamingPlanner.Viewer>
            {
                At(new Vector2Int(2, 5), 101f, 100f),
                At(new Vector2Int(2, 5), 100f, 102f),
                At(new Vector2Int(2, 5), 99f, 99f),
            };

            var single = new List<FragmentKey>();
            StreamingPlanner.CollectWanted(Grid, host, Radius, single);
            List<FragmentKey> wanted = Wanted(host, others);
            Assert.LessOrEqual(wanted.Count, single.Count + 8, "players standing together load almost nothing extra");
            Assert.AreEqual(new HashSet<FragmentKey>(wanted).Count, wanted.Count);
        }

        [Test]
        public void NearestDistance_IsTheClosestViewer()
        {
            StreamingPlanner.Viewer host = At(new Vector2Int(0, 0), 10f, 10f);
            var others = new List<StreamingPlanner.Viewer> { At(new Vector2Int(5, 0), 10f, 10f) };
            var key = new FragmentKey(new Vector2Int(5, 0), Vector2Int.zero);

            Assert.Greater(StreamingPlanner.Distance(Grid, host, key), 1000f);
            Assert.AreEqual(0f, StreamingPlanner.NearestDistance(Grid, host, others, key), 1e-4f);
            Assert.AreEqual(0f, StreamingPlanner.NearestRegionDistance(Grid, host, others, new Vector2Int(5, 0)), 1e-4f);
            Assert.AreEqual(StreamingPlanner.Distance(Grid, host, key), StreamingPlanner.NearestDistance(Grid, host, null, key), 1e-4f);
        }

        [Test]
        public void Locate_FindsTheRegionOfAPositionOutsideTheKnownOne()
        {
            Vector2Int known = new Vector2Int(3, -2);
            StreamingPlanner.Viewer located = StreamingPlanner.Locate(Grid, known, new Vector2(Grid.PitchX * 2f + 5f, -7f), Vector2.right);

            Assert.AreEqual(new Vector2Int(5, -3), located.Region);
            Assert.AreEqual(5f, located.Local.x, 1e-3f);
            Assert.AreEqual(Grid.PitchZ - 7f, located.Local.y, 1e-3f);

            StreamingPlanner.Viewer inside = StreamingPlanner.Locate(Grid, known, new Vector2(12f, 30f), Vector2.right);
            Assert.AreEqual(known, inside.Region);
            Assert.AreEqual(new Vector2(12f, 30f), inside.Local);
        }

        private static int Overlap(List<FragmentKey> a, List<FragmentKey> b)
        {
            var set = new HashSet<FragmentKey>(a);
            int both = 0;
            foreach (FragmentKey key in b)
            {
                if (set.Contains(key)) both++;
            }

            return both;
        }
    }
}
