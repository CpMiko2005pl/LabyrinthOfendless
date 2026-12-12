using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Barriers.Tests
{
    public class CollapseTests
    {
        [Test]
        public void EveryPermanentBlockHasADetourEvenWithOtherSitesBuried()
        {
            int count = 0;
            for (int i = 0; i < 4; i++)
            {
                var region = RegionGenerator.Generate(1977, new Vector2Int(0, i));
                var sites = BarrierSites.Pick(region);
                var fallen = new System.Collections.Generic.List<BarrierSite>();
                foreach (var site in sites)
                {
                    if (!site.Collapse) continue;
                    count++;
                    Assert.IsFalse(BarrierSites.IsBridge(region, site));
                    fallen.Add(site);
                }
                if (fallen.Count > 0)
                    Assert.IsTrue(BarrierSites.KeepsRegionConnected(region, fallen.GetRange(0, fallen.Count - 1), fallen[fallen.Count - 1]));
            }
            Assert.That(count, Is.GreaterThanOrEqualTo(4));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SupportAndPileAreMutuallyExclusive(bool restored)
        {
            var model = Object.Instantiate(Resources.Load<GameObject>("Barriers/Collapse"));
            try
            {
                var kit = Resources.Load<BarrierKit>("Barriers/Kit");
                var collapse = model.AddComponent<BarrierCollapse>();
                collapse.Setup(kit, restored);
                var post = model.transform.Find("Prop");
                var pile = model.transform.Find("Pile");
                var hit = model.GetComponent<BoxCollider>();
                Assert.That(collapse.IsSupport(hit), Is.EqualTo(!restored));
                Assert.That(pile.gameObject.activeSelf, Is.EqualTo(restored));
                Assert.That(post.gameObject.activeSelf, Is.EqualTo(!restored));
                Assert.IsNotNull(kit.Dust.mainTexture);
                if (!restored)
                {
                    Assert.That(post.GetComponent<Renderer>().bounds.Intersects(hit.bounds));
                    Assert.IsTrue(collapse.Strike());
                    Assert.IsFalse(collapse.IsSupport(hit));
                }
                else
                {
                    Assert.IsTrue(model.GetComponent<NavMeshObstacle>().carving);
                    Assert.IsTrue(pile.GetComponent<Renderer>().bounds.size.y > 2);
                }
                Assert.IsFalse(collapse.Strike());
            }
            finally { Object.DestroyImmediate(model); }
        }
    }
}
