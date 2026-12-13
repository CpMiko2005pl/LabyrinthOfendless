using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Notes;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Notes
{
    public sealed class NoteJournalTests
    {
        private string _path;

        [SetUp]
        public void PointAtTemporaryJournal()
        {
            _path = Path.Combine(Path.GetTempPath(), "loe-journal-test-" + System.Guid.NewGuid().ToString("N") + ".json");
            NoteJournal.StoragePath = _path;
        }

        [TearDown]
        public void RestoreJournal()
        {
            NoteJournal.StoragePath = null;
            if (File.Exists(_path)) File.Delete(_path);
        }

        private static FieldNote FirstWithPicture()
        {
            foreach (var note in NoteCatalog.Entries)
                if (NoteCatalog.HasPicture(note)) return note;
            Assert.Fail("No page has a picture");
            return null;
        }

        [Test]
        public void Catalogue_HasUniquePagesInDepthOrder_AndEveryPictureKeepsItsProportions()
        {
            var ids = new HashSet<string>();
            var voices = new HashSet<string>();
            int previous = 0, pictures = 0;
            Assert.That(NoteCatalog.Count, Is.EqualTo(46));
            foreach (var page in NoteCatalog.Entries)
            {
                Assert.That(ids.Add(page.id), Is.True, page.id);
                Assert.That(page.page, Is.EqualTo(page.id));
                Assert.That(page.title, Is.Not.Empty, page.id);
                Assert.That(page.author, Is.Not.Empty, page.id);
                voices.Add(page.author);
                Assert.That(page.body.Length, Is.GreaterThan(60), page.id);
                Assert.That(page.depth, Is.GreaterThanOrEqualTo(previous), page.id);
                previous = page.depth;
                var art = NoteCatalog.Picture(page);
                Assert.That(art, Is.Not.Null, page.id);
                pictures++;
                Assert.That(art.width, Is.GreaterThan(700), page.id);
                Assert.That(NoteCatalog.Aspect(page), Is.InRange(1.3f, 1.7f), page.id + " was stretched on import");
            }
            Assert.That(pictures, Is.EqualTo(NoteCatalog.Count));
            Assert.That(voices.Count, Is.GreaterThanOrEqualTo(7));
        }

        [Test]
        public void Next_FollowsCatalogueOrderByDepth_AndNeverRepeatsWhileUnreadRemain()
        {
            var catalog = new List<FieldNote>
            {
                new() { id = "a", depth = 0 }, new() { id = "b", depth = 0 }, new() { id = "c", depth = 1 },
                new() { id = "d", depth = 3 }, new() { id = "e", depth = 3 },
            };
            var read = new HashSet<string>();
            FieldNote Next(int depth, ICollection<string> reserved = null) =>
                NoteJournal.Choose(catalog, n => read.Contains(n.id), _ => true, depth, reserved, 0);

            Assert.That(Next(-3).id, Is.EqualTo("a"), "behind the start counts as depth 0");
            Assert.That(Next(5).id, Is.EqualTo("a"), "earliest unread page first, even deep in");
            Assert.That(Next(0, new[] { "a" }).id, Is.EqualTo("b"), "a page shown at another place is not offered twice");
            read.Add("a");
            Assert.That(Next(0).id, Is.EqualTo("b"));
            read.Add("b");
            Assert.That(Next(0), Is.Null, "depth 0 is read out while deeper pages remain: no repeats");
            Assert.That(Next(1).id, Is.EqualTo("c"));
            Assert.That(Next(2, new[] { "c" }), Is.Null);
            read.Add("c");
            Assert.That(Next(3).id, Is.EqualTo("d"));
            read.Add("d");
            read.Add("e");
            var again = Next(1);
            Assert.That(again, Is.Not.Null, "once everything is read, old pages may lie again");
            Assert.That(again.depth, Is.LessThanOrEqualTo(1));
        }

        [Test]
        public void PageWithoutPicture_IsNeverPlaced()
        {
            var catalog = new List<FieldNote> { new() { id = "drawn", depth = 0 }, new() { id = "missing", depth = 0 } };
            var chosen = NoteJournal.Choose(catalog, _ => false, n => n.id != "missing", 0, new[] { "drawn" }, 0);
            Assert.That(chosen, Is.Null);

        }

        [Test]
        public void EveryPageIsOfferedInGeneratedLands_WithoutRepeats()
        {
            var read = new HashSet<string>();
            for (int y = 0; y <= 20; y++)
            for (int x = 1; x <= 16 && read.Count < NoteCatalog.Count; x++)
            {
                var land = LandMap.Of(90210, new Vector2Int(x, y));
                var next = NoteJournal.Choose(NoteCatalog.Entries, n => read.Contains(n.id), NoteCatalog.HasPicture, y, null, x, land);
                if (next == null) continue;
                Assert.That(NoteCatalog.HasPicture(next), Is.True, next.id);
                Assert.That(next.depth, Is.LessThanOrEqualTo(y));
                if (!string.IsNullOrEmpty(next.land)) Assert.That(next.land, Is.EqualTo(land.ToString()));
                Assert.That(read.Add(next.id), Is.True, next.id);
            }
            Assert.That(read.Count, Is.EqualTo(NoteCatalog.Count));
        }

        [TestCase(LandKind.HunterQuarter, 4, 31)]
        [TestCase(LandKind.Popielisko, 7, 35)]
        [TestCase(LandKind.BladeMury, 11, 39)]
        [TestCase(LandKind.Glebia, 16, 43)]
        public void LocalPagesComeFirst_AndStayLocalEvenOnRereading(LandKind land, int depth, int first)
        {
            var reserved = new HashSet<string>();
            for (int i = 0; i < 4; i++)
            {
                string id = $"leaf-{first + i}";
                Assert.That(NoteJournal.Next(depth + i / 2, reserved, 0, land).id, Is.EqualTo(id));
                reserved.Add(id);
                var page = new[] { NoteCatalog.Find(id) };
                Assert.That(NoteJournal.Choose(page, _ => false, _ => true, depth + i / 2 - 1, null, 0, land), Is.Null);
                Assert.That(NoteJournal.Choose(page, _ => true, _ => true, 99, null, 0, LandKind.DeadForest), Is.Null);
            }
            Assert.That(NoteJournal.Next(99, reserved, 0, land).id, Is.EqualTo("leaf-01"));
        }

        [Test]
        public void VersionOneJournalKeepsOrderAndEmptiedPlacesAfterANewPage()
        {
            File.WriteAllText(_path, @"{""version"":1,""found"":[""leaf-30"",""leaf-01"",""leaf-18""],
                ""runs"":[{""seed"":37,""spots"":[4294967297]}]}");
            NoteJournal.BeginRun(37);
            Assert.That(NoteJournal.FoundThisRun, Is.EqualTo(1));
            NoteJournal.Collect(37, 42, NoteJournal.Next(7, land: LandKind.Popielisko));
            NoteJournal.Reload();
            Assert.That(NoteJournal.IsTaken(37, 4294967297L), Is.True);
            Assert.That(NoteJournal.FoundThisRun, Is.EqualTo(2));
            Assert.That(NoteJournal.Collected, Has.Count.EqualTo(4));
            Assert.That(NoteJournal.Collected[0].title, Is.EqualTo("Margines"));
            Assert.That(NoteJournal.Collected[1].title, Is.EqualTo("Guzik"));
            Assert.That(NoteJournal.Collected[2].id, Is.EqualTo("leaf-18"));
            Assert.That(NoteJournal.Collected[3].id, Is.EqualTo("leaf-35"));
        }

        [Test]
        public void CollectedPage_DoesNotComeBack_AfterReloadOrContinue()
        {
            var note = FirstWithPicture();
            const int seed = 4242;
            const long spot = 123456789L;
            NoteJournal.BeginRun(seed);
            Assert.That(NoteJournal.Next(0), Is.SameAs(note));
            NoteJournal.Collect(seed, spot, note);

            Assert.That(NoteJournal.IsTaken(seed, spot), Is.True);
            Assert.That(NoteJournal.Next(0), Is.Not.SameAs(note));
            Assert.That(NoteJournal.FoundThisRun, Is.EqualTo(1));

            // A new session continuing the same run reads the file again.
            NoteJournal.Reload();
            NoteJournal.BeginRun(seed);
            Assert.That(NoteJournal.IsTaken(seed, spot), Is.True, "the emptied place stays empty");
            Assert.That(NoteJournal.Contains(note), Is.True);
            Assert.That(NoteJournal.Collected, Has.Count.EqualTo(1));
            Assert.That(NoteJournal.IsTaken(seed + 1, spot), Is.False, "another world has its own places");
        }

        [Test]
        public void Journal_SurvivesDeathAndANewRun()
        {
            var note = FirstWithPicture();
            const int seed = 77;
            NoteJournal.BeginRun(seed);
            NoteJournal.Collect(seed, 1L, note);
            NoteJournal.EndRun();

            Assert.That(NoteJournal.FoundThisRun, Is.EqualTo(1), "the death summary still counts the run's pages");
            Assert.That(NoteJournal.Count, Is.EqualTo(1));
            Assert.That(NoteJournal.IsTaken(seed, 1L), Is.False, "death forgets the run's emptied places");

            NoteJournal.Reload();
            NoteJournal.BeginRun(seed);
            Assert.That(NoteJournal.Contains(note), Is.True, "the page outlives death");
            Assert.That(NoteJournal.FoundThisRun, Is.Zero);
            Assert.That(NoteJournal.Next(0), Is.Not.SameAs(note));

            NoteJournal.Collect(seed, 2L, NoteJournal.Next(0));
            NoteJournal.ForgetRun(seed);
            Assert.That(NoteJournal.IsTaken(seed, 2L), Is.False, "a new game in the same seed starts with full places");
            Assert.That(NoteJournal.Count, Is.EqualTo(2));
            Assert.That(NoteJournal.Collected[0], Is.SameAs(note), "discovery order is kept");
        }
    }
}
