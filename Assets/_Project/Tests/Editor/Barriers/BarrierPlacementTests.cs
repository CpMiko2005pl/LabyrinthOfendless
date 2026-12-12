using System.Collections.Generic;
using System.Linq;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Notes;
using LabyrinthOfEndless.Trade;
using LabyrinthOfEndless.Traps;
using LabyrinthOfEndless.Vignettes;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers.Tests
{
    /// <summary>Review 12c point 9: a barrier stands on nothing else the world puts down.</summary>
    public class BarrierPlacementTests
    {
        private const int WorldSeed = 1977;
        private static Dictionary<Vector2Int, RegionBundle> s_bundles;

        private static readonly Vector2Int[] Regions =
        {
            new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(-1, 1), new Vector2Int(1, 1), new Vector2Int(0, 2),
            new Vector2Int(1, 3), new Vector2Int(0, -1), new Vector2Int(2, 2), new Vector2Int(-2, 4), new Vector2Int(3, 1),
            new Vector2Int(0, 5), new Vector2Int(1, 6), new Vector2Int(-1, 7), new Vector2Int(2, 8), new Vector2Int(0, 9),
        };

        private static IEnumerable<Vector2Int> Wide()
        {
            for (int i = 0; i < 60; i++) yield return new Vector2Int(i % 7 - 3, i / 7 + 1);
        }

        private static RegionBundle Bundle(Vector2Int region)
        {
            s_bundles ??= new Dictionary<Vector2Int, RegionBundle>();
            if (!s_bundles.TryGetValue(region, out var bundle))
                s_bundles.Add(region, bundle = RegionBundle.Generate(WorldSeed, region, new RegionSettings()));
            return bundle;
        }

        private static int Chebyshev(Vector2Int a, Vector2Int b) => Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));

        private static IEnumerable<Vector2Int> Ends(BarrierSite site)
        {
            yield return site.Node;
            yield return MazeDirections.Step(site.Node, site.Direction);
        }

        [Test]
        public void SitesOfTheBundleKeepTheRoutePromiseToo()
        {
            foreach (var coordinates in Regions)
            {
                var bundle = Bundle(coordinates);
                var sites = BarrierSites.Pick(bundle);
                Assert.That(RouteChecker.FindTrap(bundle.Region, sites), Is.Null, coordinates.ToString());
                var again = BarrierSites.Pick(Bundle(coordinates));
                Assert.That(again.Select(s => s.Id), Is.EqualTo(sites.Select(s => s.Id)));
            }
        }

        [Test]
        public void NoBarrierOnABellLine_WhateverThePlayersStart()
        {
            int lines = 0, avoided = 0;
            var far = new Vector2(-1e7f, -1e7f);
            foreach (var coordinates in Wide())
            {
                var bundle = Bundle(coordinates);
                var region = bundle.Region;
                var bells = new HashSet<Vector2Int>();
                BarrierSites.AddBellLines(region, bundle.Dressing.Props, bells);
                var starts = new[] { far, region.AbsoluteOrigin, region.AbsoluteOrigin + new Vector2(region.SizeX, region.SizeZ) * 0.5f };
                var sites = BarrierSites.Pick(bundle);
                foreach (var start in starts)
                foreach (var line in TrapSites.Plan(bundle, start))
                {
                    lines++;
                    Assert.IsTrue(bells.Contains(line.Node) && bells.Contains(line.Far), "the bell lines miss a planned line in " + coordinates);
                    foreach (var site in sites)
                        foreach (var end in Ends(site))
                            Assert.That(end != line.Node && end != line.Far, "barrier on a bell line in " + coordinates);
                }
                // The strict rule changes the pick where the plain maze would have used a bell line.
                var plain = BarrierSites.Pick(region);
                foreach (var site in plain)
                    if (Ends(site).Any(bells.Contains)) avoided++;
            }
            Assert.That(lines, Is.GreaterThan(0), "no region of the sample has a bell line");
            Debug.Log($"[Barriers] {lines} bell lines checked; {avoided} sites of the plain maze pick would have stood on one");
        }

        [Test]
        public void BellLines_AreFoundForEveryLitCamp()
        {
            int camps = 0;
            foreach (var coordinates in Regions)
            {
                var bundle = Bundle(coordinates);
                if (!bundle.Dressing.Props.Any(p => p.Kind == PropKind.FirePit && p.Lit && p.Chamber >= 0)) continue;
                camps++;
                var bells = new HashSet<Vector2Int>();
                BarrierSites.AddBellLines(bundle.Region, bundle.Dressing.Props, bells);
                Assert.That(bells.Count, Is.GreaterThan(0));
            }
            Assert.That(camps, Is.GreaterThan(0));
            var none = new HashSet<Vector2Int>();
            BarrierSites.AddBellLines(Bundle(Regions[0]).Region, new List<PropPlacement>(), none);
            Assert.IsEmpty(none);
        }

        [Test]
        public void NoBarrierBesideAPropOrALandmark()
        {
            var region = Bundle(new Vector2Int(0, 2)).Region;
            var plain = BarrierSites.Pick(region);
            Assert.That(plain.Count, Is.GreaterThan(2));
            foreach (var site in plain)
            {
                var middle = region.GetNodeCenter(site.Node) + MazeDirections.ToVector3(site.Direction) * (MazeMetrics.NodePitch * 0.5f);
                var prop = new PropPlacement(PropKind.Crate, -1, middle + new Vector3(0.3f, 0, 0.2f), Quaternion.identity, Vector3.one,
                    new Vector3(0.8f, 0.4f, 0.4f), PropFootprint.FromBox(middle, Quaternion.identity, new Vector3(0.8f, 0.4f, 0.4f)), false, false, 1u);
                var occupied = BarrierSites.Occupied(region, new[] { prop }, null);
                Assert.IsTrue(Ends(site).All(occupied.Contains), "a crate in the passage leaves a barrier ends free");
                Assert.That(BarrierSites.Pick(region, occupied).Any(s => s.Id == site.Id), Is.False);

                var landmark = new Landmark(LandmarkKind.Tower, middle, 0f, 10f, 4f, 1u);
                occupied = BarrierSites.Occupied(region, null, new[] { landmark });
                Assert.IsTrue(Ends(site).All(occupied.Contains), "a landmark at the passage leaves a barrier end free");
                Assert.That(BarrierSites.Pick(region, occupied).Any(s => s.Id == site.Id), Is.False);
            }
            // A prop a few cells away does not move anything.
            var far = new PropPlacement(PropKind.Crate, -1, region.GetNodeCenter(1, 1), Quaternion.identity, Vector3.one,
                Vector3.one, PropFootprint.FromBox(region.GetNodeCenter(1, 1), Quaternion.identity, Vector3.one), false, false, 1u);
            Assert.That(BarrierSites.Pick(region, BarrierSites.Occupied(region, new[] { far }, null)).Select(s => s.Id),
                Is.EqualTo(plain.Select(s => s.Id)));
        }

        [Test]
        public void NoBarrierBesideACampPropOrANotePage()
        {
            int notes = 0;
            foreach (var coordinates in Regions)
            {
                var bundle = Bundle(coordinates);
                var region = bundle.Region;
                var sites = BarrierSites.Pick(bundle);
                foreach (var note in NoteSites.Plan(bundle))
                foreach (var spot in note.Candidates)
                {
                    notes++;
                    foreach (var site in sites)
                    {
                        var middle = region.GetNodeCenter(site.Node) + MazeDirections.ToVector3(site.Direction) * (MazeMetrics.NodePitch * 0.5f);
                        Assert.That(Vector2.Distance(new Vector2(middle.x, middle.z), new Vector2(spot.x, spot.z)), Is.GreaterThan(3f),
                            "barrier on a note page in " + coordinates);
                    }
                }
                foreach (var prop in bundle.Dressing.Props)
                {
                    if (prop.Chamber < 0 || prop.Chamber >= region.Chambers.Count) continue;
                    foreach (var site in sites)
                    {
                        var middle = region.GetNodeCenter(site.Node) + MazeDirections.ToVector3(site.Direction) * (MazeMetrics.NodePitch * 0.5f);
                        Assert.That(Vector2.Distance(new Vector2(middle.x, middle.z), new Vector2(prop.Position.x, prop.Position.z)),
                            Is.GreaterThan(Mathf.Max(prop.Size.x, prop.Size.z) * 0.5f + 2f), "barrier on a prop in " + coordinates);
                    }
                }
            }
            Assert.That(notes, Is.GreaterThan(0));
        }

        [Test]
        public void NoBarrierInAVignetteATraderSlotOrADeadEnd()
        {
            int vignettes = 0, traders = 0;
            var into = new List<VignetteSite>();
            foreach (var coordinates in Regions)
            {
                var bundle = Bundle(coordinates);
                var sites = BarrierSites.Pick(bundle);
                VignetteSites.Pick(bundle, into);
                foreach (var vignette in into)
                {
                    vignettes++;
                    foreach (var site in sites)
                        foreach (var end in Ends(site))
                            Assert.That(Chebyshev(end, vignette.Node), Is.GreaterThan(2), "barrier at a vignette in " + coordinates);
                }
                if (TraderSites.TryPick(bundle, out var trader))
                {
                    traders++;
                    foreach (var site in sites)
                        foreach (var end in Ends(site))
                            Assert.That(Chebyshev(end, trader.Node), Is.GreaterThan(2), "barrier at a trader in " + coordinates);
                }
                foreach (var site in sites)
                    foreach (var end in Ends(site))
                        foreach (var dead in bundle.Region.DeadEnds)
                            Assert.That(Chebyshev(end, dead), Is.GreaterThan(2));
            }
            Assert.That(vignettes, Is.GreaterThan(0));
            Assert.That(traders, Is.GreaterThan(0));
        }

        [Test]
        public void NoBarrierInOrNextToAHideoutChamberOrStart_AnomaliesStayReachable()
        {
            int anomalies = 0;
            for (int i = 0; i < 400 && anomalies < 4; i++)
            {
                var coordinates = new Vector2Int(i % 3, 16 + i % 5);
                var region = RegionGenerator.Generate(300 + i, coordinates);
                var chamber = region.Chambers.FirstOrDefault(c => c.Kind == ChamberKind.Anomaly);
                if (chamber == null) continue;
                anomalies++;
                var sites = BarrierSites.Pick(region);
                foreach (var site in sites)
                    foreach (var end in Ends(site))
                    {
                        Assert.That(region.GetChamberIndex(end.x, end.y), Is.Negative);
                        foreach (var node in chamber.Nodes.allPositionsWithin)
                            Assert.That(Chebyshev(end, node), Is.GreaterThan(2), "barrier inside an anomaly, seed " + (300 + i));
                    }
                // The chamber is still reachable with every collapse down and every loop gate shut.
                Assert.That(RouteChecker.FindTrap(region, sites), Is.Null);
                var cuts = sites.Where(s => s.Collapse || !BarrierSites.IsBridge(region, s)).ToList();
                if (cuts.Count > 0)
                    Assert.IsTrue(BarrierSites.KeepsRegionConnected(region, cuts.Take(cuts.Count - 1).ToList(), cuts[cuts.Count - 1]));
            }
            Assert.That(anomalies, Is.GreaterThan(0), "no anomaly region in the sample");
        }
    }
}
