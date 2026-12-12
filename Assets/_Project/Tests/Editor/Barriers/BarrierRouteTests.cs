using System.Collections.Generic;
using System.Linq;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers.Tests
{
    /// <summary>Review 12c point 2: no order of closing gates and dropping collapses may wall the player in.</summary>
    public class BarrierRouteTests
    {
        private const int Seeds = 300;

        private static RegionData Region(int i)
            => RegionGenerator.Generate(4000 + i * 7919, new Vector2Int(i % 7 - 3, i % 5 - 1), i % 4);

        [Test]
        public void NoReachableStateTrapsThePlayer_OverManySeedsAndVersions()
        {
            int sites = 0, collapses = 0, bridgeGates = 0, regions = 0, withCollapse = 0;
            for (int i = 0; i < Seeds; i++)
            {
                var region = Region(i);
                var picked = BarrierSites.Pick(region);
                Assert.That(RouteChecker.FindTrap(region, picked), Is.Null, "seed index " + i);

                // The static form of the same promise: every collapse and every gate on a loop edge
                // gone at once, the region is still in one piece.
                var cuts = picked.Where(s => s.Collapse || !BarrierSites.IsBridge(region, s)).ToList();
                if (cuts.Count > 0)
                    Assert.IsTrue(BarrierSites.KeepsRegionConnected(region, cuts.Take(cuts.Count - 1).ToList(), cuts[cuts.Count - 1]),
                        "seed index " + i);
                foreach (var site in picked.Where(s => s.Collapse))
                    Assert.IsFalse(BarrierSites.IsBridge(region, site), "a collapse on a bridge, seed index " + i);

                regions++;
                sites += picked.Count;
                collapses += picked.Count(s => s.Collapse);
                withCollapse += picked.Any(s => s.Collapse) ? 1 : 0;
                bridgeGates += picked.Count(s => !s.Collapse && BarrierSites.IsBridge(region, s));
            }
            Debug.Log($"[Barriers] new rule over {regions} regions: {sites / (float)regions:F2} sites, {collapses / (float)regions:F2} collapses, "
                + $"{bridgeGates / (float)regions:F2} gates on bridges per region; {withCollapse} regions with a collapse");
            Assert.That(sites / (float)regions, Is.GreaterThanOrEqualTo(3f));
        }

        [Test]
        public void TheOldSelection_LeavesRegionsWhereThePlayerCanBeWalledIn_TheNewOneDoesNot()
        {
            int trapped = 0, legacySites = 0, newSites = 0, legacyCollapses = 0, newCollapses = 0, regions = 0;
            string example = null;
            for (int i = 0; i < Seeds; i++)
            {
                var region = Region(i);
                var old = LegacyBarrierSites.Pick(region);
                var now = BarrierSites.Pick(region);
                legacySites += old.Count;
                newSites += now.Count;
                legacyCollapses += old.Count(s => s.Collapse);
                newCollapses += now.Count(s => s.Collapse);
                regions++;
                string trap = RouteChecker.FindTrap(region, old);
                if (trap != null)
                {
                    trapped++;
                    example ??= "seed index " + i + ": " + trap;
                }
                Assert.That(RouteChecker.FindTrap(region, now), Is.Null);
            }
            Debug.Log($"[Barriers] old rule: {trapped} of {regions} regions with a soft-lock ({example}); "
                + $"sites per region old {legacySites / (float)regions:F2}, new {newSites / (float)regions:F2}; "
                + $"collapses old {legacyCollapses / (float)regions:F2}, new {newCollapses / (float)regions:F2}");
            Assert.That(trapped, Is.GreaterThan(0), "the checker no longer finds the soft-lock of the review");
        }

        [Test]
        public void TheReviewScenario_CollapseBehindYouAndAGateThatLiftsFromTheFarSide_IsRejected()
        {
            // Two straight corridor edges on the same loop: the old check accepts the collapse (a
            // detour exists when the gate counts as open), the new one must not allow both.
            int found = 0;
            for (int i = 0; i < Seeds && found < 3; i++)
            {
                var region = Region(i);
                var edges = StraightEdges(region).Where(s => !BarrierSites.IsBridge(region, s)).ToList();
                for (int g = 0; g < edges.Count; g++)
                for (int c = 0; c < edges.Count; c++)
                {
                    if (g == c) continue;
                    var gate = edges[g];
                    var collapse = new BarrierSite(region, edges[c].Node, edges[c].Direction, true);
                    var old = new List<BarrierSite> { gate, collapse };
                    if (!LegacyBarrierSites.HasDetour(region, old, collapse)) continue;
                    if (RouteChecker.FindTrap(region, old) == null) continue;
                    found++;
                    Assert.IsFalse(BarrierSites.KeepsRegionConnected(region, new[] { gate }, collapse),
                        "the pair walls the player in and must not be accepted together, seed index " + i);
                    g = c = edges.Count;
                }
            }
            Assert.That(found, Is.GreaterThan(0), "no region has the review's scenario");
        }

        [Test]
        public void AGateOnABridgeIsKept_BecauseNoRouteLeadsAroundIt()
        {
            int bridgeGates = 0;
            for (int i = 0; i < 60; i++)
            {
                var region = Region(i);
                foreach (var site in BarrierSites.Pick(region))
                    if (!site.Collapse && BarrierSites.IsBridge(region, site)) bridgeGates++;
            }
            Assert.That(bridgeGates, Is.GreaterThan(0));
        }

        [Test]
        public void ClosedGate_LiftsOnlyFromTheSideItWasShutFrom()
        {
            var gate = new GateState();
            Assert.IsTrue(gate.Close(1));
            Assert.IsTrue(gate.CanLift(1));
            Assert.IsFalse(gate.CanLift(-1));
        }

        [Test]
        public void ShiftedRegion_HasNewSites_AndStaleStateForTheOldOnesIsIgnored()
        {
            var gates = new Dictionary<long, GateState>();
            var fallen = new HashSet<long>();
            var before = BarrierSites.Pick(RegionGenerator.Generate(77, new Vector2Int(0, 2), 0));
            var after = BarrierSites.Pick(RegionGenerator.Generate(77, new Vector2Int(0, 2), 1));
            foreach (var site in before)
            {
                if (site.Collapse) fallen.Add(site.Id);
                else
                {
                    var state = new GateState();
                    state.Close(1);
                    gates[site.Id] = state;
                }
            }
            string json = JsonUtility.ToJson(BarrierCheckpoint.Capture(5, 9, fallen, gates));
            var restoredGates = new Dictionary<long, GateState>();
            var restoredFallen = new HashSet<long>();
            Assert.DoesNotThrow(() => JsonUtility.FromJson<BarrierCheckpoint>(json).Apply(5, 9, restoredFallen, restoredGates));
            foreach (var site in after)
            {
                Assert.IsFalse(restoredFallen.Contains(site.Id));
                Assert.IsFalse(restoredGates.ContainsKey(site.Id));
            }
        }

        internal static List<BarrierSite> StraightEdges(RegionData region)
        {
            var edges = new List<BarrierSite>();
            for (int x = 2; x < region.NodesX - 2; x++)
            for (int y = 2; y < region.NodesY - 2; y++)
            foreach (var dir in new[] { MazeDirection.North, MazeDirection.East })
            {
                var a = new Vector2Int(x, y);
                var b = MazeDirections.Step(a, dir);
                if (region.GetOpenCount(a.x, a.y) == 2 && region.GetOpenCount(b.x, b.y) == 2 && region.IsOpen(a, dir)
                    && region.IsOpen(a, MazeDirections.Opposite(dir)) && region.IsOpen(b, dir))
                    edges.Add(new BarrierSite(region, a, dir));
            }
            return edges;
        }
    }
}
