using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Items
{
    public sealed class LootFieldTests
    {
        [Test]
        public void CollectedSpotStaysEmptyAndUncollectedSpotMovesAfterReload()
        {
            var go = new GameObject();
            try
            {
                var field = go.AddComponent<LootField>();
                var crates = System.Array.Empty<Vector3>();
                var first = new WorldSpot(11, default, Vector3.left);
                var second = new WorldSpot(12, default, Vector3.right);
                field.Sync(1, new[] { first, second }, crates, default);
                var items = go.GetComponentsInChildren<Pickup>();
                Assert.AreEqual(2, items.Length);
                field.Collect(System.Array.Find(items, p => p.Key.Item2 == 11));
                field.Sync(1, System.Array.Empty<WorldSpot>(), crates, default);
                Assert.IsNull(go.GetComponentInChildren<Pickup>());
                var moved = new WorldSpot(12, default, Vector3.back);
                field.Sync(1, new[] { moved, first }, crates, default);
                items = go.GetComponentsInChildren<Pickup>();
                Assert.AreEqual(1, items.Length);
                Assert.AreEqual(moved.Position, items[0].transform.position);
                Assert.AreEqual(GameLayers.Interactable, items[0].gameObject.layer);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void StackIdentitySurvivesOriginShift()
        {
            var shift = new Vector3(-384, 0, 384);
            var position = new Vector3(-12.21f, 0, 15.32f);
            Assert.AreEqual(LootField.CrateId(position, default),
                LootField.CrateId(position + shift + Vector3.up * .46f, -shift));
        }
    }
}
