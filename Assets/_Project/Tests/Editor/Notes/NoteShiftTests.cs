using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Notes;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Notes
{
    /// <summary>
    /// The Shift rebuilds a region: its note places are new, so a place emptied in the old
    /// layout says nothing about the new one, and a page already read is never laid out again.
    /// </summary>
    public sealed class NoteShiftTests
    {
        private const int Seed = 90210;

        [Test]
        public void ARegionAtVersions0And1_SharesNoNotePlace()
        {
            var regions = new[] { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(-2, 3) };
            int compared = 0;
            foreach (Vector2Int region in regions)
            {
                List<NoteSite> before = NoteSites.Plan(RegionBundle.Generate(Seed, region, 0, new RegionSettings()));
                List<NoteSite> after = NoteSites.Plan(RegionBundle.Generate(Seed, region, 1, new RegionSettings()));
                var taken = new HashSet<long>();
                foreach (NoteSite site in before)
                {
                    taken.Add(site.Id);
                }

                foreach (NoteSite site in after)
                {
                    Assert.That(taken.Contains(site.Id), Is.False, $"{region}: {site.Kind} place of version 1 counts as emptied in version 0");
                    Assert.That(site.Region, Is.EqualTo(region));
                    compared++;
                }
            }

            Assert.That(compared, Is.GreaterThan(4));
        }

        [Test]
        public void Version0_KeepsTheIdsOfOldJournals()
        {
            Assert.That(NoteSites.MakeId(new Vector2Int(-3, 12), NoteSiteKind.Bones, 777, 0),
                Is.EqualTo(NoteSites.MakeId(new Vector2Int(-3, 12), NoteSiteKind.Bones, 777)));
            Assert.That(NoteSites.MakeId(new Vector2Int(-3, 12), NoteSiteKind.Bones, 777, 1),
                Is.Not.EqualTo(NoteSites.MakeId(new Vector2Int(-3, 12), NoteSiteKind.Bones, 777)));
        }

        [Test]
        public void APageReadInTheOldLayout_IsNotLaidOutInTheNewOne()
        {
            var catalog = new List<FieldNote>
            {
                new FieldNote { id = "a", depth = 0 },
                new FieldNote { id = "b", depth = 0 },
                new FieldNote { id = "c", depth = 0 },
            };
            var read = new HashSet<string>();
            // The old layout's place offered "a", and the player took it.
            FieldNote first = NoteJournal.Choose(catalog, n => read.Contains(n.id), _ => true, 0, null, NoteSites.MakeId(Vector2Int.zero, NoteSiteKind.DeadEnd, 5, 0));
            Assert.That(first.id, Is.EqualTo("a"));
            read.Add(first.id);

            // The rebuilt region has a new place at the same node: it offers the next unread page.
            FieldNote next = NoteJournal.Choose(catalog, n => read.Contains(n.id), _ => true, 0, null, NoteSites.MakeId(Vector2Int.zero, NoteSiteKind.DeadEnd, 5, 1));
            Assert.That(next.id, Is.EqualTo("b"));
        }
    }
}
