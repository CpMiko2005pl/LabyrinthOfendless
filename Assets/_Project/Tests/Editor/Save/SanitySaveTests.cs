using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Save;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Save
{
    /// <summary>Save version 7: the player's sanity survives "Kontynuuj"; older files read with a clear head.</summary>
    public sealed class SanitySaveTests
    {
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "loe-save-test-" + Path.GetRandomFileName() + ".txt");
            Core.Sanity.TakeStart();
        }

        [TearDown]
        public void TearDown()
        {
            Core.Sanity.TakeStart();
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }
        }

        [Test]
        public void ANewSave_KeepsTheSanity()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 8, Sanity = 0.3712f });
            Assert.That(File.ReadAllLines(_path)[0], Is.EqualTo("LOE-SAVE " + GameSave.CurrentVersion));
            Assert.That(GameSave.CurrentVersion, Is.GreaterThanOrEqualTo(7));

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.Sanity, Is.EqualTo(0.3712f), "written round-trip, not rounded");
            Assert.That(loaded.Version, Is.EqualTo(GameSave.CurrentVersion));
        }

        [Test]
        public void AVersionSixSave_ReadsWithAClearHead()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 8, Bandages = 2, Sanity = 0.2f });
            var lines = new List<string>(File.ReadAllLines(_path));
            lines[0] = "LOE-SAVE 6";
            int sanity = lines.IndexOf("0.2");
            lines.RemoveRange(sanity, lines.Count - 1 - sanity); // version 6 ends with the Shift lines
            File.WriteAllLines(_path, lines);

            Assert.That(GameSaveFile.TryRead(_path, out GameSave old), Is.True);
            Assert.That(old.Sanity, Is.EqualTo(1f));
            Assert.That(old.Bandages, Is.EqualTo(2), "the rest of the file still reads");
        }

        [Test]
        public void ABrokenSanityLine_IsDamage()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 8, Sanity = 0.5f });
            var lines = new List<string>(File.ReadAllLines(_path));
            int at = lines.IndexOf("0.5");
            Assert.That(at, Is.GreaterThan(0));

            foreach (string broken in new[] { "1.5", "-0.1", "x", "NaN", "0.5 0.5", "" })
            {
                lines[at] = broken;
                File.WriteAllLines(_path, lines);
                Assert.That(GameSaveFile.TryRead(_path, out _), Is.False, "sanity line '" + broken + "'");
            }
        }

        [Test]
        public void AContinuedRun_StartsAtTheSavedSanity_Once()
        {
            Assert.That(Core.Sanity.TakeStart(), Is.EqualTo(1f), "a new run starts clear-headed");

            GameSaveFile.Write(_path, new GameSave { Seed = 8, Sanity = 0.42f });
            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Core.Sanity.StartAt(loaded.Sanity);
            Assert.That(Core.Sanity.TakeStart(), Is.EqualTo(0.42f));
            Assert.That(Core.Sanity.TakeStart(), Is.EqualTo(1f), "the next world starts clear-headed again");
        }
    }
}
