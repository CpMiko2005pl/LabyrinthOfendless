using System.Collections.Generic;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Save;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Save
{
    public sealed class ContinueLootTests
    {
        private GameObject _host;

        [TearDown]
        public void TearDown()
        {
            HideoutCheckpoint.ForgetPendingLoot();
            if (_host != null)
            {
                Object.DestroyImmediate(_host);
            }
        }

        // Review finding 4: "Kontynuuj" applies the save in the first LateUpdate, possibly before
        // PlayerSupplies.Start has created the LootField.
        [Test]
        public void TakenLoot_AppliedBeforeTheLootFieldExists_IsNotLost()
        {
            Assert.That(Object.FindFirstObjectByType<LootField>(), Is.Null, "the test needs a scene without a LootField");
            var save = new GameSave();
            save.LootSpots.Add(11);
            save.Crates.Add(22);
            HideoutCheckpoint.ApplyBody(save, null);

            Assert.That(HideoutCheckpoint.PendingLoot, Is.EqualTo(2), "kept until a field exists");

            // PlayerSupplies.Start creates the field and raises FieldCreated, which SaveContinue routes here.
            _host = new GameObject("Loot");
            LootField field = _host.AddComponent<LootField>();
            HideoutCheckpoint.OnLootFieldCreated(field);
            Assert.That(HideoutCheckpoint.PendingLoot, Is.Zero);
            var spots = new List<long>();
            var crates = new List<long>();
            field.CopyTaken(spots, crates);
            Assert.That(spots, Is.EqualTo(new[] { 11L }));
            Assert.That(crates, Is.EqualTo(new[] { 22L }));
        }
    }
}
