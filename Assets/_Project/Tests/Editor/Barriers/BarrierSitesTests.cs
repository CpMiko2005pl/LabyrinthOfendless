using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers.Tests
{
    public class BarrierSitesTests
    {
        [TestCase(17, 0)]
        [TestCase(619, 3)]
        [TestCase(914, 7)]
        public void StraightClearAndRepeatable(int seed, int depth)
        {
            var region = RegionGenerator.Generate(seed, new Vector2Int(0, depth));
            var sites = BarrierSites.Pick(region);
            var repeat = BarrierSites.Pick(region);
            Assert.That(sites.Count, Is.InRange(3, 6));
            for (int i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                Assert.That(repeat[i].Id, Is.EqualTo(site.Id));
                Assert.That(region.IsOpen(site.Node, site.Direction));
                foreach (var node in new[] { site.Node, MazeDirections.Step(site.Node, site.Direction) })
                {
                    Assert.That(region.GetOpenCount(node.x, node.y), Is.EqualTo(2));
                    Assert.That(region.IsOpen(node, site.Direction));
                    Assert.That(region.IsOpen(node, MazeDirections.Opposite(site.Direction)));
                    Assert.That((node - region.StartNode).sqrMagnitude, Is.GreaterThanOrEqualTo(36));
                    Assert.That(region.GetChamberIndex(node.x, node.y), Is.Negative);
                    Assert.That(region.IsHideout(node.x, node.y), Is.False);
                }
                for (int j = 0; j < i; j++)
                    Assert.That((sites[j].Node - site.Node).sqrMagnitude, Is.GreaterThanOrEqualTo(64));
            }
        }
    }
}
