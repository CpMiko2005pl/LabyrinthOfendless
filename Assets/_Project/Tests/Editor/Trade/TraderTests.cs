using System.Collections.Generic;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Trade;
using LabyrinthOfEndless.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Trade
{
    public sealed class TraderTests
    {
        private const int WorldSeed = 1977;

        [Test]
        public void Sites_AreFreeDeadEndsWithAClosedBackWall_InAboutSixOfTenRegions_NeverAtHome()
        {
            Assert.That(TraderSites.TryPick(RegionGenerator.Generate(WorldSeed, Vector2Int.zero), out _), Is.False, "no trader where the player wakes");

            int regions = 0;
            int traders = 0;
            for (int y = -1; y <= 3; y++)
            {
                for (int x = -2; x <= 2; x++)
                {
                    var coordinates = new Vector2Int(x, y);
                    if (coordinates == Vector2Int.zero)
                    {
                        continue;
                    }

                    RegionData region = RegionGenerator.Generate(WorldSeed, coordinates);
                    regions++;
                    if (!TraderSites.TryPick(region, out TraderSite site))
                    {
                        continue;
                    }

                    traders++;
                    Vector2Int node = site.Node;
                    Assert.That(region.IsDeadEnd(node.x, node.y), Is.True);
                    Assert.That(region.IsOpen(node, site.Wall), Is.False, "the slot is in a wall");
                    Assert.That(region.IsOpen(node, MazeDirections.Opposite(site.Wall)), Is.True, "the wall faces the way in");
                    Assert.That(region.IsHideout(node.x, node.y), Is.False);
                    Assert.That(region.LootNodes, Has.No.Member(node));
                    Assert.That(region.EnemySpawnNodes, Has.No.Member(node));
                    Assert.That(region.GetChamberIndex(node.x, node.y), Is.EqualTo(-1));
                    Assert.That(site.Region, Is.EqualTo(coordinates));

                    TraderSites.TryPick(RegionGenerator.Generate(WorldSeed, coordinates), out TraderSite again);
                    Assert.That(again.Id, Is.EqualTo(site.Id), "the same trader on every visit");
                    Assert.That(again.Node, Is.EqualTo(site.Node));
                }
            }

            Assert.That(traders, Is.InRange(regions * 3 / 10, regions * 9 / 10), "about six regions in ten have a trader");
        }

        [Test]
        public void Prices_RiseWithDepth()
        {
            var shallow = new List<TradeOffer>();
            var deep = new List<TradeOffer>();
            TradeOffers.Fill(1, shallow);
            TradeOffers.Fill(12, deep);
            Assert.That(deep.Count, Is.EqualTo(shallow.Count));
            for (int i = 0; i < shallow.Count; i++)
            {
                Assert.That(deep[i].Give, Is.EqualTo(shallow[i].Give));
                Assert.That(deep[i].GiveCount, Is.GreaterThan(shallow[i].GiveCount), $"offer {i} costs more deeper in");
                Assert.That(deep[i].GetCount, Is.EqualTo(shallow[i].GetCount));
            }
        }

        [Test]
        public void Execute_PaysAndGives_OnlyWhenBothSidesCanDoIt()
        {
            var bag = new Supplies();
            var ammo = new PistolAmmo(8, 8, 4);
            var offer = new TradeOffer(TradeGood.Stones, 3, TradeGood.Ammo, TradeOffers.RoundsPerDeal);

            bag.RestoreThrowables(2, 0, 0);
            Assert.That(TradeOffers.Execute(bag, ammo, offer, 3), Is.EqualTo(TradeResult.CannotAfford));
            Assert.That(bag.Stones, Is.EqualTo(2), "nothing taken when the player cannot pay");

            bag.RestoreThrowables(5, 0, 0);
            Assert.That(TradeOffers.Execute(bag, ammo, offer, 0), Is.EqualTo(TradeResult.SoldOut));
            Assert.That(TradeOffers.Execute(bag, ammo, offer, 3), Is.EqualTo(TradeResult.Done));
            Assert.That(bag.Stones, Is.EqualTo(2));
            Assert.That(ammo.Reserve, Is.EqualTo(4 + TradeOffers.RoundsPerDeal));

            var full = new PistolAmmo(8, 8, 15);
            bag.RestoreThrowables(5, 0, 0);
            Assert.That(TradeOffers.Execute(bag, full, offer, 3), Is.EqualTo(TradeResult.NoRoom));
            Assert.That(bag.Stones, Is.EqualTo(5), "nothing taken when the rounds would not fit");

            var bandage = new TradeOffer(TradeGood.Flare, 1, TradeGood.Bandage, 1);
            bag.RestoreThrowables(0, 2, 0);
            Assert.That(TradeOffers.Execute(bag, ammo, bandage, 1), Is.EqualTo(TradeResult.Done));
            Assert.That(bag.Flares, Is.EqualTo(1));
            Assert.That(bag.Bandages, Is.EqualTo(1));
        }

        [Test]
        public void Ledger_CountsDealsPerTraderAndResets()
        {
            TradeLedger.Reset();
            Assert.That(TradeLedger.DealsLeft(7), Is.EqualTo(TradeOffers.DealsPerTrader));
            TradeLedger.Record(7);
            TradeLedger.Record(7);
            Assert.That(TradeLedger.DealsLeft(7), Is.EqualTo(TradeOffers.DealsPerTrader - 2));
            Assert.That(TradeLedger.DealsLeft(8), Is.EqualTo(TradeOffers.DealsPerTrader));
            TradeLedger.Reset();
            Assert.That(TradeLedger.DealsLeft(7), Is.EqualTo(TradeOffers.DealsPerTrader));
        }

        [TestCase(TradeGood.Stones, 1, "1 kamień")]
        [TestCase(TradeGood.Stones, 3, "3 kamienie")]
        [TestCase(TradeGood.Stones, 5, "5 kamieni")]
        [TestCase(TradeGood.Chalk, 12, "12 kresek kredy")]
        [TestCase(TradeGood.Chalk, 22, "22 kreski kredy")]
        [TestCase(TradeGood.Ammo, 2, "2 naboje")]
        [TestCase(TradeGood.Bandage, 1, "1 bandaż")]
        [TestCase(TradeGood.Flare, 2, "2 flary")]
        public void Describe_UsesPolishPlurals(TradeGood good, int count, string expected)
        {
            Assert.That(TradeOffers.Describe(good, count), Is.EqualTo(expected));
        }
    }
}
