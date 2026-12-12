using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Save;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Save
{
    /// <summary>Save version 3: the stones, flares and chalk in the pockets and the chalk marks (package S).</summary>
    public sealed class ThrowablesSaveTests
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
        }

        private static ChalkMark Mark(float x, byte shape)
        {
            return new ChalkMark
            {
                Position = new Vector3(x, 1.43f, -1234.567f),
                Normal = new Vector3(0f, 0f, -1f),
                Along = new Vector3(0.0872f, 0.9962f, 0f),
                Shape = shape,
                Size = 0.418f,
                Seed = 0.73f,
            };
        }

        [Test]
        public void PocketsAndMarks_RoundTrip()
        {
            var save = new GameSave { Seed = 1977, Stones = 4, Flares = 2, Chalk = 37 };
            save.ChalkMarks.Add(new SavedChalkMark { RegionX = -3, RegionY = 12, Mark = Mark(812.25f, 3) });
            save.ChalkMarks.Add(new SavedChalkMark { RegionX = 0, RegionY = 0, Mark = Mark(-5.5f, 0) });

            GameSaveFile.Write(_path, save);
            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);

            Assert.That(loaded.Stones, Is.EqualTo(4));
            Assert.That(loaded.Flares, Is.EqualTo(2));
            Assert.That(loaded.Chalk, Is.EqualTo(37));
            Assert.That(loaded.ChalkMarks.Count, Is.EqualTo(2));
            SavedChalkMark first = loaded.ChalkMarks[0];
            Assert.That(first.RegionX, Is.EqualTo(-3));
            Assert.That(first.RegionY, Is.EqualTo(12));
            Assert.That(first.Mark.Shape, Is.EqualTo(3));
            Assert.That(Vector3.Distance(first.Mark.Position, new Vector3(812.25f, 1.43f, -1234.567f)), Is.LessThan(0.002f));
            Assert.That(Vector3.Distance(first.Mark.Along, new Vector3(0.0872f, 0.9962f, 0f)), Is.LessThan(1e-4f));
            Assert.That(first.Mark.Normal.z, Is.EqualTo(-1f));
            Assert.That(first.Mark.Size, Is.EqualTo(0.418f).Within(1e-5f));
            Assert.That(first.Mark.Seed, Is.EqualTo(0.73f).Within(1e-5f));
        }

        [Test]
        public void AVersionTwoSave_ReadsWithEmptyPockets()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 8, Bandages = 1 });
            var lines = new List<string>(File.ReadAllLines(_path));
            lines[0] = "LOE-SAVE 2";
            // Version 2 had no pockets line, marks count, daily line, deals line, Shift lines, sanity line, vignette line or cage line before the footer.
            lines.RemoveRange(lines.Count - 10, 9);
            File.WriteAllLines(_path, lines);

            Assert.That(GameSaveFile.TryRead(_path, out GameSave loaded), Is.True);
            Assert.That(loaded.Bandages, Is.EqualTo(1));
            Assert.That(loaded.Stones + loaded.Flares + loaded.Chalk, Is.EqualTo(0));
            Assert.That(loaded.ChalkMarks, Is.Empty);
        }

        [Test]
        public void ADailyRun_KeepsItsSeed_AndOlderSavesReadAsNormal()
        {
            GameSaveFile.Write(_path, new GameSave { Seed = 20261212, DailySeed = 20261212 });
            Assert.That(GameSaveFile.TryRead(_path, out GameSave daily), Is.True);
            Assert.That(daily.DailySeed, Is.EqualTo(20261212));

            GameSaveFile.Write(_path, new GameSave { Seed = 8 });
            Assert.That(GameSaveFile.TryRead(_path, out GameSave normal), Is.True);
            Assert.That(normal.DailySeed, Is.Null);

            var lines = new List<string>(File.ReadAllLines(_path));
            lines[0] = "LOE-SAVE 3";
            lines.RemoveRange(lines.Count - 8, 7); // the daily line, the deals line (version 5), the two Shift lines (version 6), the sanity line (version 7), the vignette line (version 8) and the cage line (version 9)
            File.WriteAllLines(_path, lines);
            Assert.That(GameSaveFile.TryRead(_path, out GameSave old), Is.True);
            Assert.That(old.DailySeed, Is.Null);
        }

        [Test]
        public void ABrokenMarkLine_IsDamage()
        {
            var save = new GameSave();
            save.ChalkMarks.Add(new SavedChalkMark { Mark = Mark(1f, 1) });
            GameSaveFile.Write(_path, save);
            string text = File.ReadAllText(_path);
            File.WriteAllText(_path, text.Replace(" 0.418 ", " x "));

            Assert.That(GameSaveFile.TryRead(_path, out _), Is.False);
        }

        [Test]
        public void MarksCopiedFromTheWorld_ComeBackInTheirRegions()
        {
            var world = new ChalkMarks();
            world.Add(new Vector2Int(1, 2), Mark(1f, 0));
            world.Add(new Vector2Int(1, 2), Mark(2f, 4));
            world.Add(new Vector2Int(-7, 0), Mark(3f, 5));
            var saved = new List<SavedChalkMark>();
            HideoutCheckpoint.CopyChalkMarks(world, saved);
            Assert.That(saved.Count, Is.EqualTo(3));

            var restored = new ChalkMarks();
            restored.UseWorld(5);
            restored.Add(new Vector2Int(9, 9), Mark(9f, 0));
            HideoutCheckpoint.RestoreChalkMarks(1977, saved, restored);

            Assert.That(restored.Seed, Is.EqualTo(1977));
            Assert.That(restored.Count, Is.EqualTo(3));
            Assert.That(restored.In(new Vector2Int(9, 9)), Is.Empty, "marks that were not saved are gone");
            Assert.That(restored.In(new Vector2Int(1, 2)).Count, Is.EqualTo(2));
            Assert.That(restored.In(new Vector2Int(1, 2))[1].Shape, Is.EqualTo(4), "order kept, oldest first");
            Assert.That(restored.In(new Vector2Int(-7, 0))[0].Position.x, Is.EqualTo(3f));
        }
    }
}
