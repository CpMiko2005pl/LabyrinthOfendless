using System.Collections.Generic;
using LabyrinthOfEndless.Captives;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Captives
{
    public sealed class CaptiveSitesTests
    {
        private const int Seed = 1977;
        private static Dictionary<(Vector2Int, int), RegionBundle> s_bundles;

        // Deep enough for cages; a spread of columns so there are plenty of camps.
        private static readonly Vector2Int[] Deep =
        {
            new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(-1, 2), new Vector2Int(0, 3),
            new Vector2Int(1, 3), new Vector2Int(-1, 3), new Vector2Int(0, 4), new Vector2Int(2, 4),
            new Vector2Int(-2, 5), new Vector2Int(0, 6),
        };

        private static RegionBundle Bundle(Vector2Int region, int version = 0)
        {
            s_bundles ??= new Dictionary<(Vector2Int, int), RegionBundle>();
            if (!s_bundles.TryGetValue((region, version), out RegionBundle bundle))
            {
                bundle = RegionBundle.Generate(Seed, region, version, new RegionSettings());
                s_bundles.Add((region, version), bundle);
            }

            return bundle;
        }

        [Test]
        public void ShallowRegionsHaveNoCages()
        {
            foreach (Vector2Int region in new[] { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(-1, 1), new Vector2Int(1, 0) })
            {
                Assert.That(CaptiveSites.Plan(Bundle(region)), Is.Empty, "region " + region);
            }
        }

        [Test]
        public void PlanIsTheSameEveryTime()
        {
            foreach (Vector2Int region in Deep)
            {
                List<CaptiveSite> first = CaptiveSites.Plan(Bundle(region));
                List<CaptiveSite> again = CaptiveSites.Plan(RegionBundle.Generate(Seed, region, new RegionSettings()));
                Assert.That(again.Count, Is.EqualTo(first.Count), "region " + region);
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.That(again[i].Id, Is.EqualTo(first[i].Id));
                    Assert.That(again[i].Position, Is.EqualTo(first[i].Position));
                    Assert.That(again[i].Yaw, Is.EqualTo(first[i].Yaw));
                    Assert.That(again[i].Fate, Is.EqualTo(first[i].Fate));
                    Assert.That(again[i].Seed, Is.EqualTo(first[i].Seed));
                }
            }
        }

        [Test]
        public void AboutEveryThirdCampFireHasACage()
        {
            int fires = 0;
            int cages = 0;
            foreach (Vector2Int region in Deep)
            {
                RegionBundle bundle = Bundle(region);
                foreach (PropPlacement prop in bundle.Dressing.Props)
                {
                    fires += CaptiveSites.IsCampFire(bundle.Region, prop) ? 1 : 0;
                }

                cages += CaptiveSites.Plan(bundle).Count;
            }

            Assert.That(fires, Is.GreaterThan(10), "too few camp fires to judge");
            Assert.That(cages, Is.GreaterThan(0));
            float share = cages / (float)fires;
            Assert.That(share, Is.InRange(0.12f, 0.5f), $"{cages} cages at {fires} camp fires");
        }

        [Test]
        public void CagesStandClearBesideTheirFireFacingIt()
        {
            int checkedSites = 0;
            foreach (Vector2Int region in Deep)
            {
                RegionBundle bundle = Bundle(region);
                RegionData data = bundle.Region;
                IReadOnlyList<PropPlacement> props = bundle.Dressing.Props;
                foreach (CaptiveSite site in CaptiveSites.Plan(bundle))
                {
                    checkedSites++;
                    Vector3 toFire = site.Fire - site.Position;
                    toFire.y = 0f;
                    Assert.That(toFire.magnitude, Is.InRange(CaptiveSites.NearFire - 0.01f, CaptiveSites.FarFire + 0.01f));
                    Assert.That(Vector3.Dot(site.Rotation * Vector3.forward, toFire.normalized), Is.GreaterThan(0.99f), "door toward the fire");

                    PropFootprint footprint = CaptiveSites.Footprint(site.Position, site.Yaw);
                    Chamber chamber = ChamberOf(data, site.FireNode);
                    Assert.That(chamber, Is.Not.Null, "fire outside any chamber");
                    var min = new Vector2(chamber.WorldMin.x, chamber.WorldMin.z);
                    var max = new Vector2(chamber.WorldMax.x, chamber.WorldMax.z);
                    Assert.That(footprint.IsInside(min, max), Is.True, "cage inside its chamber");
                    for (int i = 0; i < props.Count; i++)
                    {
                        Assert.That(props[i].Footprint.Overlaps(footprint), Is.False, $"cage over a {props[i].Kind}");
                    }
                }
            }

            Assert.That(checkedSites, Is.GreaterThan(0));
        }

        [Test]
        public void IdsAreUniqueKindEightAndChangeWithTheShift()
        {
            var seen = new HashSet<long>();
            foreach (Vector2Int region in Deep)
            {
                foreach (CaptiveSite site in CaptiveSites.Plan(Bundle(region)))
                {
                    Assert.That(seen.Add(site.Id), Is.True, "duplicate id");
                    Assert.That((site.Id >> 20) & 0xF, Is.EqualTo(CaptiveSites.SpotKind));
                    Assert.That(site.Region, Is.EqualTo(region));
                }
            }

            RegionData rebuilt = Bundle(Deep[0], 1).Region;
            RegionData original = Bundle(Deep[0]).Region;
            var node = new Vector2Int(10, 10);
            Assert.That(CaptiveSites.IdOf(rebuilt, node), Is.Not.EqualTo(CaptiveSites.IdOf(original, node)));
        }

        [Test]
        public void FatesComeInAboutFourThreeThree()
        {
            var counts = new int[3];
            const int n = 3000;
            for (int i = 0; i < n; i++)
            {
                counts[(int)CaptiveSites.FateOf(4242, new Vector2Int(i % 64, i / 64))]++;
            }

            Assert.That(counts[(int)CaptiveFate.Helps] / (float)n, Is.InRange(0.35f, 0.45f));
            Assert.That(counts[(int)CaptiveFate.Flees] / (float)n, Is.InRange(0.25f, 0.35f));
            Assert.That(counts[(int)CaptiveFate.Robs] / (float)n, Is.InRange(0.25f, 0.35f));
        }

        private static Chamber ChamberOf(RegionData region, Vector2Int node)
        {
            int index = region.GetChamberIndex(node.x, node.y);
            return index >= 0 ? region.Chambers[index] : null;
        }
    }
}
