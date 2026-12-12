using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Save;
using LabyrinthOfEndless.Vignettes;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Save
{
    /// <summary>Save version 8: "Kontynuuj" keeps the attempt at the gates and the vignette rounds taken; older files read without them.</summary>
    public sealed class VignetteSaveTests
    {
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "loe-save-test-" + Path.GetRandomFileName() + ".txt");
            VignetteContinue.Forget();
        }

        [TearDown]
        public void TearDown()
        {
            VignetteContinue.Forget();
            GameSaveFile.Delete(_path);
        }

        [Test]
        public void TheAttemptAndTheRoundsTaken_SurviveTheSave()
        {
            var save = new GameSave { Seed = 4, GateAttempt = 638_700_000_000_000_001L };
            save.VignetteAmmo.Add(-9_000_000_000L);
            save.VignetteAmmo.Add(77L);
            GameSaveFile.Write(_path, save);
            Assert.That(GameSave.CurrentVersion, Is.GreaterThanOrEqualTo(8));

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.GateAttempt, Is.EqualTo(638_700_000_000_000_001L));
            Assert.That(loaded.VignetteAmmo, Is.EqualTo(new[] { -9_000_000_000L, 77L }));
        }

        [Test]
        public void AVersionSevenSave_ReadsWithNoAttemptAndNothingTaken()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 4, Bandages = 3, Sanity = 0.25f, GateAttempt = 5 });
            var lines = new List<string>(File.ReadAllLines(_path));
            lines[0] = "LOE-SAVE 7";
            lines.RemoveRange(lines.Count - 3, 2); // version 7 ends with the sanity line (the vignette and cage lines are newer)
            File.WriteAllLines(_path, lines);

            Assert.That(GameSaveFile.TryRead(_path, out GameSave old), Is.True);
            Assert.That(old.GateAttempt, Is.EqualTo(0L));
            Assert.That(old.VignetteAmmo, Is.Empty);
            Assert.That(old.Sanity, Is.EqualTo(0.25f), "the rest of the file still reads");
            Assert.That(old.Bandages, Is.EqualTo(3));
        }

        [Test]
        public void ABrokenVignetteLine_IsDamage()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 4, GateAttempt = 9 });
            var lines = new List<string>(File.ReadAllLines(_path));
            Assert.That(lines[lines.Count - 3], Is.EqualTo("9 0"));
            foreach (string broken in new[] { "9", "9 2 1", "-1 0", "x 0", "9 -1", "" })
            {
                lines[lines.Count - 3] = broken;
                File.WriteAllLines(_path, lines);
                Assert.That(GameSaveFile.TryRead(_path, out _), Is.False, "vignette line '" + broken + "'");
            }
        }

        [Test]
        public void AContinuedRun_GetsTheRoundsAndTheAttempt_ANewRunStartsAfresh()
        {
            var taken = new HashSet<long> { 1, 2, 3 };
            Assert.That(VignetteContinue.TakeFor(taken), Is.EqualTo(0L), "a new run: a new attempt");
            Assert.That(taken, Is.Empty, "and the rounds lie in the vignettes again");

            VignetteContinue.Prepare(new List<long> { 41, 42 }, 1234L);
            Assert.That(VignetteContinue.TakeFor(taken), Is.EqualTo(1234L));
            Assert.That(taken, Is.EquivalentTo(new[] { 41L, 42L }), "the rounds taken before the save stay taken");

            Assert.That(VignetteContinue.TakeFor(taken), Is.EqualTo(0L), "only once");
            Assert.That(taken, Is.Empty);
        }
    }
}
