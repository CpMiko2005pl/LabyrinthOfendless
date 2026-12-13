using System.Reflection;
using LabyrinthOfEndless.Items;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Items
{
    public sealed class FlashlightTests
    {
        [Test]
        public void BatteryOnlyDrainsWhenLitAndExhaustionRequiresRestart()
        {
            var bag = new Supplies();
            var lamp = bag.Lamp;
            Assert.AreEqual(0, lamp.Tick(30));
            lamp.Toggle();
            Assert.AreEqual(1, lamp.Tick(0));
            Assert.AreEqual(300, lamp.Remaining);
            Assert.Less(lamp.Tick(280), 1);
            Assert.AreEqual(0, lamp.Tick(21));
            lamp.Toggle();
            Assert.IsFalse(lamp.IsOn);
            for (int i = 0; i < 3; i++) Assert.IsTrue(bag.Take(SupplyKind.Battery, null));
            Assert.IsFalse(bag.Take(SupplyKind.Battery, null));
            lamp.Toggle();
            Assert.AreEqual(1, lamp.Tick(1));
        }

        [Test]
        public void CloseSurfacesDimTheBeamWithoutChangingItsReach()
        {
            Assert.Greater(Flashlight.IntensityAt(.1f), 0);
            Assert.AreEqual(4 * Flashlight.IntensityAt(2), Flashlight.IntensityAt(4), .001f);
            Assert.AreEqual(72, Flashlight.IntensityAt(26));
        }

        [Test]
        public void BeamFollowsEyeAndCastsShadows()
        {
            var eye = new GameObject();
            try
            {
                var beam = Flashlight.Mount(eye.transform);
                Assert.AreEqual(LightType.Spot, beam.type);
                Assert.AreEqual(LightShadows.Soft, beam.shadows);
                Assert.IsFalse(beam.enabled);
                eye.transform.rotation = Quaternion.Euler(12, 72, 0);
                Assert.AreEqual(eye.transform.forward, beam.transform.forward);
            }
            finally { Object.DestroyImmediate(eye); }
        }

        // The report (docs/proba-gry-2026-12-13.md): with no keyboard in the Editor the lamp
        // was on but the beam stayed dark, because LateUpdate returned before touching it.
        // The beam follows the lamp state; no keyboard takes part in that decision.
        [Test]
        public void BeamFollowsTheLampStateWithoutAnyKeyboard()
        {
            var host = new GameObject("supplies-no-keyboard");
            var eye = new GameObject("eye");
            try
            {
                host.SetActive(false);
                var supplies = host.AddComponent<PlayerSupplies>();
                var beam = Flashlight.Mount(eye.transform);
                typeof(PlayerSupplies)
                    .GetField("_beam", BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(supplies, beam);
                var lamp = supplies.Bag.Lamp;

                supplies.UpdateBeam(1f);
                Assert.IsFalse(beam.enabled, "an unlit lamp keeps the beam dark");

                lamp.Toggle();
                Assert.IsTrue(lamp.IsOn);
                supplies.UpdateBeam(1f);
                Assert.IsTrue(beam.enabled, "a lit lamp shows its beam even with no keyboard");
                Assert.Greater(beam.intensity, 0);

                lamp.Toggle();
                Assert.IsFalse(lamp.IsOn);
                supplies.UpdateBeam(1f);
                Assert.IsFalse(beam.enabled, "switching the lamp off darkens the beam again");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(eye);
            }
        }
    }
}
