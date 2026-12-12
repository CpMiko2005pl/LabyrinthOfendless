using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Trade;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Trade
{
    /// <summary>
    /// The Shift rebuilds a region: its trader is a new one, with a ledger of its own, while
    /// version 0 keeps the trader ids older saves remember.
    /// </summary>
    public sealed class TraderShiftTests
    {
        private const int WorldSeed = 1977;

        [SetUp]
        public void SetUp()
        {
            TradeLedger.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            TradeLedger.Reset();
        }

        [Test]
        public void ARegionAtVersions0And1_SharesNoTraderLedger()
        {
            int compared = 0;
            for (int y = 1; y <= 4 && compared < 3; y++)
            {
                for (int x = -2; x <= 2 && compared < 3; x++)
                {
                    var coordinates = new Vector2Int(x, y);
                    if (!TraderSites.TryPick(RegionGenerator.Generate(WorldSeed, coordinates, 0), out TraderSite before)
                        || !TraderSites.TryPick(RegionGenerator.Generate(WorldSeed, coordinates, 1), out TraderSite after))
                    {
                        continue;
                    }

                    Assert.That(after.Id, Is.Not.EqualTo(before.Id), $"{coordinates}: the rebuilt region's trader is the old one");
                    TradeLedger.Record(before.Id);
                    TradeLedger.Record(before.Id);
                    Assert.That(TradeLedger.DealsLeft(before.Id), Is.EqualTo(TradeOffers.DealsPerTrader - 2));
                    Assert.That(TradeLedger.DealsLeft(after.Id), Is.EqualTo(TradeOffers.DealsPerTrader), $"{coordinates}: deals made with the old trader");
                    compared++;
                }
            }

            Assert.That(compared, Is.GreaterThan(0), "no region with a trader in both versions");
        }

        [Test]
        public void Version0_KeepsTheTraderIdsOfOlderSaves()
        {
            var coordinates = new Vector2Int(1, 2);
            RegionData region = RegionGenerator.Generate(WorldSeed, coordinates);
            var node = new Vector2Int(5, 7);
            long id = TraderSites.IdOf(region, node);
            Assert.That(id, Is.EqualTo(TraderSites.IdOf(RegionGenerator.Generate(WorldSeed, coordinates, 0), node)));
            Assert.That(TraderSites.IdOf(RegionGenerator.Generate(WorldSeed, coordinates, 1), node), Is.EqualTo(WorldLayout.VersionedId(id, 1)));
        }
    }
}
