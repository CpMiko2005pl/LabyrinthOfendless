using System.Collections.Generic;
using System.IO;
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
            Assert.That(NoteCatalog.Count, Is.InRange(30, 40));
            foreach (var page in NoteCatalog.Entries)
            {
                Assert.That(ids.Add(page.id), Is.True, page.id);
                Assert.That(page.page, Is.Not.Empty, page.id);
                voices.Add(page.author);
                Assert.That(page.body.Length, Is.GreaterThan(60), page.id);
                Assert.That(page.depth, Is.GreaterThanOrEqualTo(previous), page.id);
                previous = page.depth;
                var art = NoteCatalog.Picture(page);
                if (art == null) continue;
                pictures++;
                Assert.That(art.width, Is.GreaterThan(700), page.id);
                Assert.That(NoteCatalog.Aspect(page), Is.InRange(1.3f, 1.7f), page.id + " was stretched on import");
            }
            Assert.That(pictures, Is.GreaterThanOrEqualTo(21));
            Assert.That(voices.Count, Is.GreaterThanOrEqualTo(3));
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

            // Over the real catalogue: reading everything the world offers never yields a page without a picture.
            var read = new HashSet<string>();
            int withPicture = 0;
            foreach (var note in NoteCatalog.Entries)
                if (NoteCatalog.HasPicture(note)) withPicture++;
            for (int guard = 0; guard < 100; guard++)
            {
                var next = NoteJournal.Choose(NoteCatalog.Entries, n => read.Contains(n.id), NoteCatalog.HasPicture, 99, null, 0);
                if (next == null || read.Contains(next.id)) break;
                Assert.That(NoteCatalog.HasPicture(next), Is.True, next.id);
                read.Add(next.id);
            }
            Assert.That(read.Count, Is.EqualTo(withPicture));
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
