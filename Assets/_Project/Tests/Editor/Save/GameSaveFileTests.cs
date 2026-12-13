using System.IO;
using LabyrinthOfEndless.Save;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Save
{
    public sealed class GameSaveFileTests
    {
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "loe-save-test-" + Path.GetRandomFileName() + ".txt");
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }

            if (File.Exists(_path + ".tmp"))
            {
                File.Delete(_path + ".tmp");
            }

            if (Directory.Exists(GameSaveFile.TemporaryOf(_path)))
            {
                Directory.Delete(GameSaveFile.TemporaryOf(_path), true);
            }
        }

        private static GameSave Sample()
        {
            var save = new GameSave { Seed = 5, Health = 77f };
            save.LootSpots.Add(123456789);
            save.Killed.Add(987654321);
            return save;
        }

        [Test]
        public void AFileCutShortAnywhere_IsDamaged_NeverReadAsASave()
        {
            GameSaveFile.Write(_path, Sample());
            string whole = File.ReadAllText(_path);
            // Every cut before the footer is complete; only the line break after it may go.
            int end = whole.LastIndexOf(GameSave.Footer, System.StringComparison.Ordinal) + GameSave.Footer.Length;
            for (int length = 0; length < end; length++)
            {
                File.WriteAllText(_path, whole.Substring(0, length));
                Assert.That(GameSaveFile.TryRead(_path, out _), Is.False, $"cut at {length} of {whole.Length}");
                Assert.That(GameSaveFile.Probe(_path), Is.EqualTo(SaveFileState.Damaged));
            }
        }

        [Test]
        public void Writing_ReplacesTheOldSaveWhole_AndLeavesNoTemporaryFile()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 1 });
            GameSaveFile.Write(_path, Sample());

            Assert.That(File.Exists(_path + ".tmp"), Is.False);
            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.Seed, Is.EqualTo(5));
            Assert.That(GameSaveFile.Probe(_path), Is.EqualTo(SaveFileState.Readable));
        }

        [Test]
        public void AVersionOneSave_WithoutTheFooter_StillReads()
        {
            GameSaveFile.Write(_path, Sample());
            string text = File.ReadAllText(_path).Replace("LOE-SAVE " + GameSave.CurrentVersion, "LOE-SAVE 1").Replace("END", "");
            File.WriteAllText(_path, text);

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.Killed, Is.EqualTo(new[] { 987654321L }));
        }

        [Test]
        public void RoundTrip_KeepsSeedVitalsAndPlaceIds()
        {
            var save = new GameSave
            {
                Seed = 1977,
                RegionX = 1,
                RegionY = 3,
                Depth = 3,
                X = 12.5f,
                Y = -0.6f,
                Z = 400f,
                Yaw = 90f,
                HideoutId = 42,
                Health = 60f,
                AmmoLoaded = 3,
                AmmoReserve = 5,
                Bandages = 2,
                BatterySeconds = 125.5,
                FlashlightOn = true,
            };
            save.LootSpots.Add(1001);
            save.Crates.Add(-88);
            save.Killed.Add(7);
            save.Killed.Add(9);

            GameSaveFile.Write(_path, save);
            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);

            Assert.That(loaded.Version, Is.EqualTo(GameSave.CurrentVersion));
            Assert.That(loaded.Seed, Is.EqualTo(1977));
            Assert.That(loaded.RegionX, Is.EqualTo(1));
            Assert.That(loaded.RegionY, Is.EqualTo(3));
            Assert.That(loaded.Depth, Is.EqualTo(3));
            Assert.That(loaded.X, Is.EqualTo(12.5f).Within(0.001f));
            Assert.That(loaded.Y, Is.EqualTo(-0.6f).Within(0.001f));
            Assert.That(loaded.Z, Is.EqualTo(400f).Within(0.001f));
            Assert.That(loaded.Yaw, Is.EqualTo(90f).Within(0.001f));
            Assert.That(loaded.HideoutId, Is.EqualTo(42));
            Assert.That(loaded.Health, Is.EqualTo(60f).Within(0.001f));
            Assert.That(loaded.AmmoLoaded, Is.EqualTo(3));
            Assert.That(loaded.AmmoReserve, Is.EqualTo(5));
            Assert.That(loaded.Bandages, Is.EqualTo(2));
            Assert.That(loaded.BatterySeconds, Is.EqualTo(125.5).Within(0.001));
            Assert.That(loaded.FlashlightOn, Is.True);
            Assert.That(loaded.LootSpots, Is.EqualTo(new[] { 1001L }));
            Assert.That(loaded.Crates, Is.EqualTo(new[] { -88L }));
            Assert.That(loaded.Killed, Is.EqualTo(new[] { 7L, 9L }));
        }

        [Test]
        public void EmptyLists_RoundTrip()
        {
            GameSaveFile.Write(_path, new GameSave());

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.LootSpots, Is.Empty);
            Assert.That(loaded.Crates, Is.Empty);
            Assert.That(loaded.Killed, Is.Empty);
            Assert.That(loaded.FlashlightOn, Is.False);
        }

        [Test]
        public void NewerVersion_IsRefused()
        {
            File.WriteAllText(_path, "LOE-SAVE 99\n");

            Assert.That(GameSaveFile.TryRead(_path, out _), Is.False);
        }

        [Test]
        public void MissingFile_IsNotASave()
        {
            Assert.That(GameSaveFile.Exists(_path), Is.False);
            Assert.That(GameSaveFile.TryRead(_path, out _), Is.False);
            Assert.That(GameSaveFile.Probe(_path), Is.EqualTo(SaveFileState.None));
        }

        [Test]
        public void ACrashBetweenDeleteAndMove_LeavesTheWholeTemporaryFile_WhichIsRead()
        {
            GameSaveFile.Write(_path, Sample());
            File.Move(_path, GameSaveFile.TemporaryOf(_path));

            Assert.That(GameSaveFile.Probe(_path), Is.EqualTo(SaveFileState.Readable));
            Assert.That(GameSaveFile.TryRead(_path, out GameSave save), Is.True);
            Assert.That(save.Health, Is.EqualTo(77f));
        }

        [Test]
        public void AWriteCutShort_LeavesThePreviousSaveRead()
        {
            GameSaveFile.Write(_path, Sample());
            File.WriteAllText(GameSaveFile.TemporaryOf(_path), "LOE-SAVE 7\n5\n");

            Assert.That(GameSaveFile.TryRead(_path, out GameSave save), Is.True);
            Assert.That(save.Health, Is.EqualTo(77f));
        }

        [Test]
        public void Delete_RemovesTheTemporaryFileToo_SoNothingComesBackAfterDeath()
        {
            GameSaveFile.Write(_path, Sample());
            File.Copy(_path, GameSaveFile.TemporaryOf(_path));
            GameSaveFile.Delete(_path);

            Assert.That(GameSaveFile.Probe(_path), Is.EqualTo(SaveFileState.None));
        }

        [Test]
        public void AWriteThatCannotOpenItsTemporaryFile_LeavesThePreviousSaveWhole_AndDoesNotThrow()
        {
            GameSaveFile.Write(_path, Sample());
            // A folder where the .tmp file must go: the write fails the way a locked save,
            // a synchronising profile folder or a full disk fails it.
            Directory.CreateDirectory(GameSaveFile.TemporaryOf(_path));

            Assert.That(GameSaveFile.TryWrite(_path, new GameSave { Seed = 9 }), Is.False);
            Assert.DoesNotThrow(() => GameSaveFile.Write(_path, new GameSave { Seed = 9 }));

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.Seed, Is.EqualTo(5), "the previous save is still the one on disk");
            Assert.That(loaded.Health, Is.EqualTo(77f));
        }

        [Test]
        public void ASuccessfulTryWrite_ReplacesTheOldSave_AndReportsSuccess()
        {
            Assert.That(GameSaveFile.TryWrite(_path, Sample()), Is.True);
            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.Seed, Is.EqualTo(5));
            Assert.That(File.Exists(_path + ".tmp"), Is.False);
        }

        [Test]
        public void Delete_RemovesTheFile()
        {
            GameSaveFile.Write(_path, new GameSave());
            GameSaveFile.Delete(_path);
            GameSaveFile.Delete(_path);

            Assert.That(File.Exists(_path), Is.False);
        }
    }
}
