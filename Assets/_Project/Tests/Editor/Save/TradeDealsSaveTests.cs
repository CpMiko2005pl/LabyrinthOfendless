using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Save;
using LabyrinthOfEndless.Trade;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Save
{
    /// <summary>Save version 5: the deals each trader made, so "Kontynuuj" does not restock them (review 12-12b, item 4).</summary>
    public sealed class TradeDealsSaveTests
    {
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "loe-save-test-" + Path.GetRandomFileName() + ".txt");
            TradeLedger.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            TradeLedger.Reset();
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }

        [Test]
        public void DealsSurviveTheFile()
        {
            var save = new GameSave { Seed = 8 };
            save.Deals.Add(new KeyValuePair<long, int>(-5L, 1));
            save.Deals.Add(new KeyValuePair<long, int>(0x00300C0040501234L, 3));
            GameSaveFile.Write(_path, save);

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.Deals, Is.EqualTo(save.Deals));
        }

        [Test]
        public void TheLedgerComesBackAfterANewRunCleared()
        {
            TradeLedger.Record(42L);
            TradeLedger.Record(42L);
            TradeLedger.Record(7L);
            var save = new GameSave();
            TradeLedger.CopyTo(save.Deals);
            GameSaveFile.Write(_path, save);

            TradeLedger.Reset(); // the player spawns again on "Kontynuuj"
            Assert.That(TradeLedger.DealsLeft(42L), Is.EqualTo(TradeOffers.DealsPerTrader));

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            TradeLedger.Restore(loaded.Deals);
            Assert.That(TradeLedger.DealsLeft(42L), Is.EqualTo(TradeOffers.DealsPerTrader - 2));
            Assert.That(TradeLedger.DealsLeft(7L), Is.EqualTo(TradeOffers.DealsPerTrader - 1));
            Assert.That(TradeLedger.DealsLeft(99L), Is.EqualTo(TradeOffers.DealsPerTrader));
        }

        [Test]
        public void AVersionFourSave_ReadsWithNoDeals()
        {
            var save = new GameSave { Seed = 8 };
            save.Deals.Add(new KeyValuePair<long, int>(3L, 2));
            GameSaveFile.Write(_path, save);
            var lines = new List<string>(File.ReadAllLines(_path));
            lines[0] = "LOE-SAVE 4";
            // Version 4 ends with the daily line: everything after it up to the footer goes.
            int deals = lines.IndexOf("1 3 2");
            lines.RemoveRange(deals, lines.Count - 1 - deals);
            File.WriteAllLines(_path, lines);

            Assert.That(GameSaveFile.TryRead(_path, out GameSave old), Is.True);
            Assert.That(old.Deals, Is.Empty);
        }

        [Test]
        public void ABrokenDealsLine_IsDamage()
        {
            var save = new GameSave();
            save.Deals.Add(new KeyValuePair<long, int>(3L, 2));
            GameSaveFile.Write(_path, save);
            string text = File.ReadAllText(_path);
            File.WriteAllText(_path, text.Replace("1 3 2", "2 3 2"));

            Assert.That(GameSaveFile.TryRead(_path, out _), Is.False);
        }
    }
}
