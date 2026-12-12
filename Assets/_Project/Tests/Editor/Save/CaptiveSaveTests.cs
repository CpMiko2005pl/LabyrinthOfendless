using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Captives;
using LabyrinthOfEndless.Save;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Save
{
    /// <summary>Save version 9: cages broken open in the run survive "Kontynuuj"; older files read with none broken.</summary>
    public sealed class CaptiveSaveTests
    {
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "loe-save-test-" + Path.GetRandomFileName() + ".txt");
            CaptiveMemory.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            CaptiveMemory.Reset();
            GameSaveFile.Delete(_path);
        }

        [Test]
        public void BrokenCages_SurviveTheSave()
        {
            var save = new GameSave { Seed = 4 };
            save.OpenedCages.Add(-9_000_000_000L);
            save.OpenedCages.Add(77L);
            GameSaveFile.Write(_path, save);
            Assert.That(GameSave.CurrentVersion, Is.GreaterThanOrEqualTo(9));

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.OpenedCages, Is.EqualTo(new[] { -9_000_000_000L, 77L }));
        }

        [Test]
        public void AVersionEightSave_ReadsWithNoCageBroken()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 4, Bandages = 3, GateAttempt = 5 });
            var lines = new List<string>(File.ReadAllLines(_path));
            lines[0] = "LOE-SAVE 8";
            lines.RemoveAt(lines.Count - 2); // version 8 ends with the vignette line
            File.WriteAllLines(_path, lines);

            Assert.That(GameSaveFile.TryRead(_path, out GameSave old), Is.True);
            Assert.That(old.OpenedCages, Is.Empty);
            Assert.That(old.GateAttempt, Is.EqualTo(5L), "the rest of the file still reads");
            Assert.That(old.Bandages, Is.EqualTo(3));
        }

        [Test]
        public void ABrokenCageLine_IsDamage()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 4 });
            var lines = new List<string>(File.ReadAllLines(_path));
            Assert.That(lines[lines.Count - 2], Is.EqualTo("0"));
            foreach (string broken in new[] { "1", "1 x", "2 5", "-1", "x", "" })
            {
                lines[lines.Count - 2] = broken;
                File.WriteAllLines(_path, lines);
                Assert.That(GameSaveFile.TryRead(_path, out _), Is.False, "cage line '" + broken + "'");
            }
        }

        [Test]
        public void AContinuedRun_KeepsItsBrokenCages_ANewRunStartsAfresh()
        {
            CaptiveMemory.MarkOpened(41L);
            CaptiveMemory.MarkOpened(42L);
            var into = new List<long>();
            CaptiveMemory.CopyTo(into);
            Assert.That(into, Is.EqualTo(new[] { 41L, 42L }));

            CaptiveMemory.Reset();
            CaptiveMemory.PrepareContinue(into);
            CaptiveMemory.BeginRun();
            Assert.That(CaptiveMemory.IsOpened(41L), Is.True);
            Assert.That(CaptiveMemory.IsOpened(42L), Is.True);

            CaptiveMemory.BeginRun();
            Assert.That(CaptiveMemory.OpenedCount, Is.Zero, "only once: the next, new run starts clean");
        }
    }
}
