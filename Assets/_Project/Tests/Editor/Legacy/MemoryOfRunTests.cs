using LabyrinthOfEndless.Legacy;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Legacy
{
    public sealed class MemoryOfRunTests
    {
        [Test]
        public void PartialLootAndNoteSurviveReloadWithoutDuplication()
        {
            var record = new MemoryOfRun(837.5f, 15, 3, -1);
            Assert.AreEqual(6, record.Rounds);
            Assert.AreEqual(1, record.Bandages);
            record.Take(4, true);
            var copy = MemoryOfRun.Read(JsonUtility.ToJson(record));
            Assert.AreEqual(837.5f, copy.Depth);
            Assert.AreEqual(record.Note, copy.Note);
            Assert.AreEqual(2, copy.Rounds);
            Assert.AreEqual(0, copy.Bandages);
            copy.Take(10, true);
            Assert.AreEqual(0, copy.Rounds);
        }

        [Test]
        public void EmptyInventoryStillLeavesANote()
        {
            var record = new MemoryOfRun(-20, 0, 0, int.MinValue);
            Assert.AreEqual(0, record.Depth);
            Assert.AreEqual(0, record.Rounds + record.Bandages);
            Assert.IsNotEmpty(record.Note);
            Assert.IsNull(MemoryOfRun.Read("broken"));
            Assert.IsNull(MemoryOfRun.Read(""));
        }
    }
}
