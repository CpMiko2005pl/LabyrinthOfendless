using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Trade;
using LabyrinthOfEndless.Vignettes;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Vignettes
{
    public sealed class VignetteSitesTests
    {
        private const int WorldSeed = 424242;

        private static IEnumerable<Vector2Int> Regions()
        {
            for (int x = -3; x <= 3; x++)
            {
                for (int y = 0; y <= 4; y++)
                {
                    yield return new Vector2Int(x, y);
                }
            }
        }

        [Test]
        public void EveryRegionGetsOneOrTwoInFreeDeadEnds()
        {
            var sites = new List<VignetteSite>();
            int regions = 0;
            int withTwo = 0;
            foreach (Vector2Int coordinates in Regions())
            {
                RegionData region = RegionGenerator.Generate(WorldSeed, coordinates);
                VignetteSites.Pick(region, sites);
                regions++;
                Assert.That(sites.Count, Is.InRange(1, 2), "region " + coordinates);
                if (sites.Count == 2)
                {
                    withTwo++;
                }

                Vector2Int? trader = TraderSites.TryPick(region, out TraderSite post) ? post.Node : (Vector2Int?)null;
                foreach (VignetteSite site in sites)
                {
                    Vector2Int node = site.Node;
                    Assert.That(site.Region, Is.EqualTo(coordinates));
                    Assert.That(region.IsDeadEnd(node.x, node.y), Is.True, "a dead end");
                    Assert.That(region.IsOpen(node, site.Wall), Is.False, "the back wall is closed");
                    Assert.That(region.IsOpen(node, MazeDirections.Opposite(site.Wall)), Is.True, "the way in faces the back wall");
                    Assert.That(Mathf.Max(Mathf.Abs(node.x - region.StartNode.x), Mathf.Abs(node.y - region.StartNode.y)),
                        Is.GreaterThan(VignetteSites.StartClearance), "away from the start");
                    Assert.That(region.GetChamberIndex(node.x, node.y), Is.LessThan(0), "not in a chamber");
                    Assert.That(region.IsHideout(node.x, node.y), Is.False, "not in a hideout");
                    CollectionAssert.DoesNotContain(region.LootNodes, node, "not on loot");
                    CollectionAssert.DoesNotContain(region.EnemySpawnNodes, node, "not where an enemy wakes");
                    Assert.That(node, Is.Not.EqualTo(trader), "not the trader's dead end");
                    Assert.That(site.Days, Is.InRange(VignetteSites.MinDays, VignetteSites.MaxDays));
                }

                if (sites.Count == 2)
                {
                    Assert.That(sites[0].Kind, Is.Not.EqualTo(sites[1].Kind), "two of a region tell different stories");
                    Vector2Int a = sites[0].Node;
                    Vector2Int b = sites[1].Node;
                    Assert.That(Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y)), Is.GreaterThanOrEqualTo(VignetteSites.Spacing));
                }
            }

            Assert.That(withTwo, Is.GreaterThan(regions / 5), "a fair share of regions has two");
            Assert.That(withTwo, Is.LessThan(regions), "not every region has two");
        }

        [Test]
        public void BarePavingWinsOverGrass()
        {
            var sites = new List<VignetteSite>();
            float picked = 0f;
            int pickedCount = 0;
            float all = 0f;
            int allCount = 0;
            foreach (Vector2Int coordinates in Regions())
            {
                RegionData region = RegionGenerator.Generate(WorldSeed, coordinates);
                var field = new VegetationField(region, VegetationSettings.Default);
                foreach (Vector2Int node in region.DeadEnds)
                {
                    all += VignetteSites.Overgrowth(region, field, node);
                    allCount++;
                }

                VignetteSites.Pick(region, sites);
                foreach (VignetteSite site in sites)
                {
                    picked += VignetteSites.Overgrowth(region, field, site.Node);
                    pickedCount++;
                }
            }

            Assert.That(picked / pickedCount, Is.LessThan(all / allCount * 0.6f + 1e-3f), "the vignettes lie on barer floors than dead ends do on average");
        }

        [Test]
        public void PickIsRepeatableFromTheSeed()
        {
            var first = new List<VignetteSite>();
            var again = new List<VignetteSite>();
            foreach (Vector2Int coordinates in Regions())
            {
                VignetteSites.Pick(RegionGenerator.Generate(WorldSeed, coordinates), first);
                VignetteSites.Pick(RegionGenerator.Generate(WorldSeed, coordinates), again);
                Assert.That(again.Count, Is.EqualTo(first.Count));
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.That(again[i].Id, Is.EqualTo(first[i].Id));
                    Assert.That(again[i].Node, Is.EqualTo(first[i].Node));
                    Assert.That(again[i].Kind, Is.EqualTo(first[i].Kind));
                    Assert.That(again[i].Mirrored, Is.EqualTo(first[i].Mirrored));
                    Assert.That(again[i].Days, Is.EqualTo(first[i].Days));
                }
            }
        }

        [Test]
        public void EveryKindTurnsUp()
        {
            var sites = new List<VignetteSite>();
            var seen = new HashSet<VignetteKind>();
            var ids = new HashSet<long>();
            foreach (Vector2Int coordinates in Regions())
            {
                VignetteSites.Pick(RegionGenerator.Generate(WorldSeed, coordinates), sites);
                foreach (VignetteSite site in sites)
                {
                    seen.Add(site.Kind);
                    Assert.That(ids.Add(site.Id), Is.True, "ids are unique");
                }
            }

            Assert.That(seen.Count, Is.EqualTo(VignetteCatalog.KindCount));
        }

        [Test]
        public void ShiftedRegionGetsVersionedIds()
        {
            var coordinates = new Vector2Int(1, 2);
            RegionData before = RegionGenerator.Generate(WorldSeed, coordinates, 0);
            RegionData after = RegionGenerator.Generate(WorldSeed, coordinates, 1);
            var node = new Vector2Int(3, 5);
            Assert.That(VignetteSites.IdOf(after, node), Is.EqualTo(WorldLayout.VersionedId(VignetteSites.IdOf(before, node), 1)));
            Assert.That(VignetteSites.IdOf(after, node), Is.Not.EqualTo(VignetteSites.IdOf(before, node)));
        }

        [Test]
        public void LayoutsStayInsideTheDeadEnd()
        {
            for (int k = 0; k < VignetteCatalog.KindCount; k++)
            {
                IReadOnlyList<VignettePiece> pieces = VignetteCatalog.Pieces((VignetteKind)k);
                Assert.That(pieces.Count, Is.GreaterThanOrEqualTo(4), ((VignetteKind)k).ToString());
                foreach (VignettePiece piece in pieces)
                {
                    Assert.That(Mathf.Abs(piece.Local.x), Is.LessThan(VignetteCatalog.HalfWidth), ((VignetteKind)k).ToString());
                    Assert.That(piece.Local.z, Is.InRange(0f, VignetteCatalog.Depth), ((VignetteKind)k).ToString());
                    Assert.That(piece.Local.y, Is.InRange(0f, 2.5f), ((VignetteKind)k).ToString());
                }
            }
        }

        [Test]
        public void FrameTurnsWithTheBackWall()
        {
            RegionData region = RegionGenerator.Generate(WorldSeed, new Vector2Int(0, 1));
            var node = new Vector2Int(4, 4);
            for (int d = 0; d < 4; d++)
            {
                var wall = (MazeDirection)d;
                var site = new VignetteSite(1, region.Coordinates, node, wall, VignetteKind.Chained, false, 10);
                Vector3 face = site.WallFace(region);
                Vector3 outward = -MazeDirections.ToVector3(wall);
                Assert.That(Vector3.Distance(site.ToRegion(region, new Vector3(0f, 0f, 1f)), face + outward), Is.LessThan(1e-4f));
                Assert.That(Vector3.Angle(site.RotationOf(0f) * Vector3.forward, outward), Is.LessThan(0.01f));

                var mirrored = new VignetteSite(1, region.Coordinates, node, wall, VignetteKind.Chained, true, 10);
                Vector3 right = site.ToRegion(region, Vector3.right) - face;
                Vector3 left = mirrored.ToRegion(region, Vector3.right) - face;
                Assert.That(Vector3.Distance(right, -left), Is.LessThan(1e-4f), "a mirrored layout flips left for right");
            }
        }
    }
}
