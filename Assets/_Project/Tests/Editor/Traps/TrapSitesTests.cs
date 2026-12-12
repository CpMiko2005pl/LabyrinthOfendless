using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Traps
{
    public sealed class TrapSitesTests
    {
        private const int Seed = 1977;
        private static Dictionary<Vector2Int, RegionBundle> s_bundles;

        private static readonly Vector2Int[] Regions =
        {
            new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(-1, 1), new Vector2Int(1, 1),
            new Vector2Int(0, 2), new Vector2Int(1, 3), new Vector2Int(0, -1),
        };

        private static RegionBundle Bundle(Vector2Int region)
        {
            s_bundles ??= new Dictionary<Vector2Int, RegionBundle>();
            if (!s_bundles.TryGetValue(region, out RegionBundle bundle))
            {
                bundle = RegionBundle.Generate(Seed, region, new RegionSettings());
                s_bundles.Add(region, bundle);
            }

            return bundle;
        }

        private static Vector2 Start
        {
            get
            {
                RegionData home = Bundle(WorldLayout.Home).Region;
                Vector3 local = home.GetNodeCenter(home.StartNode);
                return home.AbsoluteOrigin + new Vector2(local.x, local.z);
            }
        }

        [Test]
        public void TheSameSeedGivesTheSameLines()
        {
            foreach (Vector2Int region in Regions)
            {
                List<TrapSite> first = TrapSites.Plan(Bundle(region), Start);
                List<TrapSite> again = TrapSites.Plan(RegionBundle.Generate(Seed, region, new RegionSettings()), Start);
                Assert.AreEqual(first.Count, again.Count, $"region {region}");
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.AreEqual(first[i].Id, again[i].Id, $"region {region}, line {i}");
                }
            }
        }

        [Test]
        public void HuntersStretchLinesNearTheirCamps()
        {
            int lines = 0;
            int camps = 0;
            foreach (Vector2Int region in Regions)
            {
                RegionBundle bundle = Bundle(region);
                List<TrapSite> plan = TrapSites.Plan(bundle, Start);
                lines += plan.Count;
                var lit = new HashSet<int>();
                foreach (PropPlacement prop in bundle.Dressing.Props)
                {
                    if (prop.Kind == PropKind.FirePit && prop.Lit)
                    {
                        lit.Add(prop.Chamber);
                    }
                }

                camps += lit.Count;
                Assert.LessOrEqual(plan.Count, lit.Count * 2, $"at most two lines per camp in {region}");
            }

            Assert.Greater(camps, 0, "the sample has camps");
            Assert.Greater(lines, 0, "and the hunters guard some of them");
        }

        [Test]
        public void LinesLieAcrossCorridorPassagesAFewStepsOut()
        {
            var ids = new HashSet<long>();
            foreach (Vector2Int region in Regions)
            {
                RegionData data = Bundle(region).Region;
                foreach (TrapSite site in TrapSites.Plan(Bundle(region), Start))
                {
                    Assert.IsTrue(ids.Add(site.Id), $"line {site.Id:X} listed twice");
                    Assert.AreEqual(region, site.Region);
                    Assert.IsTrue(site.Direction == MazeDirection.East || site.Direction == MazeDirection.North);
                    Assert.IsTrue(TrapSites.IsPassage(data, site.Node, site.Direction), $"{site.Node} {site.Direction}");
                    Assert.That(site.Steps, Is.InRange(TrapSites.MinSteps, TrapSites.MaxSteps));
                    Assert.AreEqual(TrapSites.SpotKind, (int)((site.Id >> 20) & 0xF), "spot kind");
                    Vector2Int tile = TrapSites.PassageTile(site.Node, site.Direction);
                    Assert.IsTrue(MazeMetrics.IsWallStrip(site.Direction == MazeDirection.East ? tile.x : tile.y), "on the strip between nodes");
                }
            }
        }

        [Test]
        public void NoLineWithinTheFirst150Metres()
        {
            Vector2 start = Start;
            int checkedLines = 0;
            foreach (Vector2Int region in Regions)
            {
                RegionData data = Bundle(region).Region;
                foreach (TrapSite site in TrapSites.Plan(Bundle(region), start))
                {
                    Vector3 centre = site.Centre;
                    Vector2 absolute = data.AbsoluteOrigin + new Vector2(centre.x, centre.z);
                    Assert.GreaterOrEqual(Vector2.Distance(absolute, start), TrapSites.StartClearance);
                    checkedLines++;
                }
            }

            // With the start pushed far away the home region may hold lines too: the rule is what keeps them out.
            List<TrapSite> unrestricted = TrapSites.Plan(Bundle(WorldLayout.Home), new Vector2(-1e5f, -1e5f));
            List<TrapSite> restricted = TrapSites.Plan(Bundle(WorldLayout.Home), start);
            Assert.LessOrEqual(restricted.Count, unrestricted.Count);
            Assert.Greater(checkedLines, 0);
        }

        [Test]
        public void APassageHasOneIdFromEitherSide()
        {
            var node = new Vector2Int(10, 7);
            long east = TrapSites.MakeId(new Vector2Int(2, 5), node, MazeDirection.East, 64);
            long west = TrapSites.MakeId(new Vector2Int(2, 5), new Vector2Int(11, 7), MazeDirection.West, 64);
            long north = TrapSites.MakeId(new Vector2Int(2, 5), node, MazeDirection.North, 64);
            long south = TrapSites.MakeId(new Vector2Int(2, 5), new Vector2Int(10, 8), MazeDirection.South, 64);
            Assert.AreEqual(east, west);
            Assert.AreEqual(north, south);
            Assert.AreNotEqual(east, north);
            Assert.AreNotEqual(east, TrapSites.MakeId(new Vector2Int(-2, 5), node, MazeDirection.East, 64));
        }

        [Test]
        public void ThePassageCentreIsBetweenTheTwoNodes()
        {
            var node = new Vector2Int(3, 4);
            Vector3 east = TrapSites.PassageCentre(node, MazeDirection.East);
            Assert.AreEqual((MazeMetrics.NodeCenter(3) + MazeMetrics.NodeCenter(4)) * 0.5f, east.x, 1e-4f);
            Assert.AreEqual(MazeMetrics.NodeCenter(4), east.z, 1e-4f);
            Vector3 north = TrapSites.PassageCentre(node, MazeDirection.North);
            Assert.AreEqual(MazeMetrics.NodeCenter(3), north.x, 1e-4f);
            Assert.AreEqual((MazeMetrics.NodeCenter(4) + MazeMetrics.NodeCenter(5)) * 0.5f, north.z, 1e-4f);
        }
    }
}
