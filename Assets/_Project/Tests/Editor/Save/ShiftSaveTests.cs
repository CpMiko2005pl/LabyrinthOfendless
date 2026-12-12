using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Save;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Save
{
    /// <summary>Save version 6: the Shift (region versions, count, play until the next) survives "Kontynuuj".</summary>
    public sealed class ShiftSaveTests
    {
        private const int WorldSeed = 1977;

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
        }

        // A run that knows a strip of regions and has shifted twice, the player far north.
        private static WorldShifts ShiftedRun()
        {
            var shifts = new WorldShifts(WorldSeed);
            for (int y = -1; y <= 6; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    shifts.Versions.Touch(new Vector2Int(x, y));
                }
            }

            shifts.Rebuild(new Vector2Int(0, 3), null);
            shifts.Rebuild(new Vector2Int(0, 6), null);
            return shifts;
        }

        [Test]
        public void TheShiftSurvivesTheFile()
        {
            WorldShifts run = ShiftedRun();
            var save = new GameSave { Seed = WorldSeed, RegionX = 0, RegionY = 6 };
            HideoutCheckpoint.CopyShift(run, save);
            Assert.That(save.RegionVersions.Count, Is.EqualTo(run.Versions.Count));
            GameSaveFile.Write(_path, save);

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.ShiftCount, Is.EqualTo(2));
            Assert.That(loaded.ShiftSecondsToNext, Is.EqualTo(run.SecondsToNext));
            Assert.That(loaded.RegionVersions, Is.EqualTo(save.RegionVersions));

            var continued = new WorldShifts(WorldSeed, HideoutCheckpoint.ShiftOf(loaded));
            var before = new List<KeyValuePair<Vector2Int, int>>();
            var after = new List<KeyValuePair<Vector2Int, int>>();
            run.Versions.CopyTo(before);
            continued.Versions.CopyTo(after);
            Assert.That(after, Is.EqualTo(before), "the regions come back at the versions they had");
            Assert.That(continued.Count, Is.EqualTo(2));
            Assert.That(continued.SecondsToNext, Is.EqualTo(run.SecondsToNext), "the clock goes on where it was");
            Assert.That(continued.SafeRegion, Is.EqualTo(new Vector2Int(0, 6)));
            Assert.That(continued.Versions.Get(new Vector2Int(0, 0)), Is.EqualTo(2));
            Assert.That(continued.Versions.Get(new Vector2Int(0, 6)), Is.EqualTo(1), "rebuilt once while the player was far from it");
        }

        [Test]
        public void AContinuedRun_NeverRebuildsTheSavedHideout()
        {
            var save = new GameSave { Seed = WorldSeed, RegionX = 1, RegionY = 0 };
            HideoutCheckpoint.CopyShift(ShiftedRun(), save);
            var continued = new WorldShifts(WorldSeed, HideoutCheckpoint.ShiftOf(save));
            int before = continued.Versions.Get(new Vector2Int(1, 0));
            for (int i = 0; i < 4; i++)
            {
                continued.Rebuild(new Vector2Int(0, 6), null);
            }

            Assert.That(continued.Versions.Get(new Vector2Int(1, 0)), Is.EqualTo(before));
            Assert.That(continued.Versions.Get(new Vector2Int(-1, 0)), Is.EqualTo(before + 4));
        }

        [Test]
        public void AVersionFiveSave_ReadsAsARunThatNeverShifted()
        {
            var save = new GameSave { Seed = WorldSeed, RegionX = 2, RegionY = 3 };
            HideoutCheckpoint.CopyShift(ShiftedRun(), save);
            GameSaveFile.Write(_path, save);
            var lines = new List<string>(File.ReadAllLines(_path));
            lines[0] = "LOE-SAVE 5";
            lines.RemoveRange(lines.Count - 6, 5); // the two Shift lines, the sanity line (version 7), the vignette line (version 8) and the cage line (version 9)
            File.WriteAllLines(_path, lines);

            Assert.That(GameSaveFile.TryRead(_path, out GameSave old), Is.True);
            Assert.That(old.ShiftCount, Is.Zero);
            Assert.That(old.RegionVersions, Is.Empty);
            Assert.That(old.ShiftSecondsToNext, Is.LessThan(0f));

            ShiftRecord record = HideoutCheckpoint.ShiftOf(old);
            Assert.That(record.SecondsToNext, Is.EqualTo(ShiftSchedule.FirstAt(WorldSeed)), "the clock starts afresh");
            Assert.That(record.SafeRegion, Is.EqualTo(new Vector2Int(2, 3)));
        }

        [Test]
        public void ABrokenVersionsLine_IsDamage()
        {
            var save = new GameSave { Seed = WorldSeed };
            save.RegionVersions.Add(new KeyValuePair<Vector2Int, int>(new Vector2Int(-4, 9), 3));
            GameSaveFile.Write(_path, save);
            Assert.That(GameSaveFile.TryRead(_path, out GameSave good), Is.True);
            Assert.That(good.RegionVersions[0].Value, Is.EqualTo(3));

            string text = File.ReadAllText(_path);
            File.WriteAllText(_path, text.Replace("1 -4 9 3", "2 -4 9 3"));
            Assert.That(GameSaveFile.TryRead(_path, out _), Is.False);

            File.WriteAllText(_path, text.Replace("1 -4 9 3", "1 -4 9 -3"));
            Assert.That(GameSaveFile.TryRead(_path, out _), Is.False, "a version below zero");
        }

        [Test]
        public void ANewRun_StartsWithoutAnyPendingShift()
        {
            WorldShifts.Restore(new ShiftRecord { Count = 3 });
            Assert.That(WorldShifts.TakePending().Count, Is.EqualTo(3));
            Assert.That(WorldShifts.TakePending(), Is.Null, "taken once");
        }
    }
}
