using LabyrinthOfEndless.Weapons;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Weapons
{
    /// <summary>A magazine of 8 and one spare magazine's worth of loose rounds.</summary>
    public sealed class PistolAmmoTests
    {
        [Test]
        public void Firing_EmptiesTheMagazineOneRoundAtATime()
        {
            var ammo = new PistolAmmo(8, 8, 8);

            for (int i = 0; i < 8; i++)
            {
                Assert.That(ammo.TryUseRound(), Is.True);
            }

            Assert.That(ammo.TryUseRound(), Is.False);
            Assert.That(ammo.Loaded, Is.Zero);
            Assert.That(ammo.Reserve, Is.EqualTo(8));
        }

        [Test]
        public void Reload_TopsUpFromTheReserve()
        {
            var ammo = new PistolAmmo(8, 3, 8);

            int moved = ammo.Reload();

            Assert.That(moved, Is.EqualTo(5));
            Assert.That(ammo.Loaded, Is.EqualTo(8));
            Assert.That(ammo.Reserve, Is.EqualTo(3));
        }

        [Test]
        public void Reload_WithAShortReserve_LoadsWhatIsLeft()
        {
            var ammo = new PistolAmmo(8, 0, 2);

            ammo.Reload();

            Assert.That(ammo.Loaded, Is.EqualTo(2));
            Assert.That(ammo.Reserve, Is.Zero);
            Assert.That(ammo.CanReload, Is.False);
        }

        [Test]
        public void CanReload_OnlyWithRoomAndRounds()
        {
            Assert.That(new PistolAmmo(8, 8, 8).CanReload, Is.False, "magazine full");
            Assert.That(new PistolAmmo(8, 4, 0).CanReload, Is.False, "no reserve");
            Assert.That(new PistolAmmo(8, 4, 1).CanReload, Is.True);
        }

        [Test]
        public void Changes_AreReported()
        {
            var ammo = new PistolAmmo(8, 1, 1);
            int changes = 0;
            ammo.Changed += () => changes++;

            ammo.TryUseRound();
            ammo.TryUseRound();
            ammo.Reload();
            ammo.AddReserve(4);

            Assert.That(changes, Is.EqualTo(3), "a shot on an empty magazine changes nothing");
            Assert.That(ammo.HasAnyAmmo, Is.True);
        }
    }
}
