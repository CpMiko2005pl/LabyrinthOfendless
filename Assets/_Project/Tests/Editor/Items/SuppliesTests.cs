using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Items
{
    public sealed class SuppliesTests
    {
        [Test]
        public void AmmoPackMustFitInReserve()
        {
            var ammo = new PistolAmmo(8, 3, 14);
            var bag = new Supplies();
            Assert.IsTrue(bag.Take(SupplyKind.Ammo, ammo));
            Assert.IsFalse(bag.Take(SupplyKind.Ammo, ammo));
            Assert.AreEqual(16, ammo.Reserve);
            Assert.AreEqual(3, ammo.Loaded);
        }

        [Test]
        public void InterruptedHoldCostsNothingAndLongHoldUsesOnlyOne()
        {
            var go = new GameObject();
            try
            {
                var health = go.AddComponent<Health>();
                health.Initialize(100);
                var bag = new Supplies();
                for (int i = 0; i < 3; i++) Assert.IsTrue(bag.Take(SupplyKind.Bandage, null));
                Assert.IsFalse(bag.Take(SupplyKind.Bandage, null));
                Assert.IsFalse(bag.DressWound(health, true, 3));
                health.ApplyDamage(new DamageInfo(90, default, default, default, null));
                Assert.IsFalse(bag.DressWound(health, true, 1));
                bag.DressWound(health, false, 0);
                Assert.IsFalse(bag.DressWound(health, true, 1));
                Assert.IsTrue(bag.DressWound(health, true, 1));
                Assert.IsFalse(bag.DressWound(health, true, 3));
                Assert.AreEqual(2, bag.Bandages);
                Assert.AreEqual(50, health.Current);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
