using System;
using LabyrinthOfEndless.UI;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    public sealed class ControlsTableTests
    {
        [Test]
        public void NoEntryIsEmpty()
        {
            foreach (ControlEntry entry in ControlsTable.All)
            {
                Assert.That(entry.Action, Is.Not.Null.And.Not.Empty, entry.Id.ToString());
                Assert.That(entry.Keys, Is.Not.Null.And.Not.Empty, entry.Id.ToString());
            }
        }

        [Test]
        public void EveryActionHasExactlyOneEntry()
        {
            foreach (ControlId id in Enum.GetValues(typeof(ControlId)))
            {
                int found = 0;
                foreach (ControlEntry entry in ControlsTable.All)
                {
                    if (entry.Id == id) found++;
                }

                Assert.That(found, Is.EqualTo(1), id.ToString());
            }
        }

        [Test]
        public void TheKeysAreThoseTheGameReads()
        {
            Assert.That(ControlsTable.Keys(ControlId.Interact), Is.EqualTo("E"));
            Assert.That(ControlsTable.Keys(ControlId.Flashlight), Is.EqualTo("F"));
            Assert.That(ControlsTable.Keys(ControlId.Bandage), Does.EndWith("H"));
            Assert.That(ControlsTable.Keys(ControlId.Sketchbook), Is.EqualTo("M"));
            Assert.That(ControlsTable.Keys(ControlId.Reload), Is.EqualTo("R"));
        }
    }
}
