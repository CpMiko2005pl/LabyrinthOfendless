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

        [TestCase(SupplyKind.Ammo)]
        [TestCase(SupplyKind.Bandage)]
        [TestCase(SupplyKind.Battery)]
        public void ModelRestsOnSurfaceInsideInteractionVolume(SupplyKind kind)
        {
            var go = new GameObject();
            try
            {
                var pickup = Pickup.Create(go.transform, kind);
                var trigger = pickup.GetComponent<BoxCollider>();
                var bounds = new Bounds(trigger.center, trigger.size + Vector3.one * .001f);
                var renderers = pickup.GetComponentsInChildren<Renderer>();
                Assert.AreEqual(1, renderers.Length);
                var mesh = pickup.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0));
                Assert.Less(mesh.GetIndexCount(0) / 3, 5000);
                var surface = renderers[0].sharedMaterial;
                Assert.IsNotNull(surface.GetTexture("_BaseMap"));
                Assert.IsNotNull(surface.GetTexture("_BumpMap"));
                var model = renderers[0].bounds;
                foreach (var renderer in renderers) model.Encapsulate(renderer.bounds);
                Assert.That(model.min.y, Is.EqualTo(0).Within(.001f));
                Assert.IsTrue(bounds.Contains(model.min) && bounds.Contains(model.max));
                Assert.IsTrue(trigger.isTrigger);
                foreach (var collider in pickup.GetComponentsInChildren<Collider>())
                    Assert.IsTrue(collider == trigger || !collider.enabled);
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
