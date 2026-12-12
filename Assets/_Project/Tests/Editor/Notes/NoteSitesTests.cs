using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Notes;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Notes
{
    public sealed class NoteSitesTests
    {
        private const int Seed = 90210;
        private static readonly Vector2Int[] Regions =
        {
            new(0, 0), new(0, 1), new(1, 1), new(-1, 2), new(0, 3), new(2, 4),
        };

        private static Dictionary<Vector2Int, RegionBundle> s_bundles;

        private static RegionBundle Bundle(Vector2Int region)
        {
            s_bundles ??= new Dictionary<Vector2Int, RegionBundle>();
            if (!s_bundles.TryGetValue(region, out var bundle))
            {
                bundle = RegionBundle.Generate(Seed, region, new RegionSettings());
                s_bundles.Add(region, bundle);
            }
            return bundle;
        }

        [Test]
        public void SamePlan_ForTheSameSeed()
        {
            foreach (var region in Regions)
            {
                var first = NoteSites.Plan(Bundle(region));
                var again = NoteSites.Plan(RegionBundle.Generate(Seed, region, new RegionSettings()));
                Assert.That(again.Count, Is.EqualTo(first.Count), region.ToString());
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.That(again[i].Id, Is.EqualTo(first[i].Id));
                    Assert.That(again[i].Kind, Is.EqualTo(first[i].Kind));
                    Assert.That(again[i].Candidates, Is.EqualTo(first[i].Candidates));
                    Assert.That(again[i].Yaw, Is.EqualTo(first[i].Yaw));
                }
            }
        }

        [Test]
        public void Sites_AreSparse_Spread_AndUnique()
        {
            var ids = new HashSet<long>();
            int total = 0;
            foreach (var region in Regions)
            {
                var bundle = Bundle(region);
                var plan = NoteSites.Plan(bundle);
                Assert.That(plan.Count, Is.InRange(1, NoteSites.PerRegion), region.ToString());
                total += plan.Count;
                var kinds = new HashSet<NoteSiteKind>();
                foreach (var site in plan)
                {
                    Assert.That(ids.Add(site.Id), Is.True, "ids are unique across regions");
                    Assert.That((site.Id >> 20) & 0xF, Is.EqualTo(NoteSites.SpotKind));
                    Assert.That(kinds.Add(site.Kind), Is.True, "one page per kind of place in a region");
                    Assert.That(site.Region, Is.EqualTo(region));
                    Assert.That(site.Depth, Is.EqualTo(Mathf.Max(0, region.y)));
                    Assert.That(site.Candidates.Length, Is.GreaterThan(0));
                    float size = bundle.Region.NodesX * MazeMetrics.NodePitch;
                    foreach (var point in site.Candidates)
                        Assert.That(point.x, Is.InRange(0f, size), "inside the region");
                }
            }
            // About one page per two or three hundred metres: regions are 384 m across.
            Assert.That(total, Is.InRange(Regions.Length, Regions.Length * NoteSites.PerRegion));
        }

        [Test]
        public void FirstPage_LiesInTheDeadEndNearestTheStart()
        {
            var bundle = Bundle(Vector2Int.zero);
            var plan = NoteSites.Plan(bundle);
            Assert.That(plan[0].Kind, Is.EqualTo(NoteSiteKind.DeadEnd));
            var region = bundle.Region;
            var start = region.GetNodeCenter(region.StartNode);
            float best = float.MaxValue;
            foreach (var node in region.LootNodes)
                best = Mathf.Min(best, (node - region.StartNode).sqrMagnitude);
            var site = plan[0].Candidates[0];
            Assert.That(Vector3.Distance(site, start), Is.LessThan(Mathf.Sqrt(best) * MazeMetrics.NodePitch + 1f));
        }

        [Test]
        public void Ids_KeepTheWorldSpotLayout()
        {
            long id = NoteSites.MakeId(new Vector2Int(-3, 12), NoteSiteKind.Bones, 777);
            Assert.That((int)((id >> 24) & 0xFFFFF), Is.EqualTo(12));
            Assert.That((int)((id >> 44) & 0xFFFFF), Is.EqualTo(-3 & 0xFFFFF));
            Assert.That((id >> 16) & 0xF, Is.EqualTo((long)NoteSiteKind.Bones));
            Assert.That(id & 0xFFFF, Is.EqualTo(777));
        }
    }
}
