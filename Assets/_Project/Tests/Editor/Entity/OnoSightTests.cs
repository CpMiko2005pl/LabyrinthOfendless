using LabyrinthOfEndless.Entity;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Entity
{
    public sealed class OnoSightTests
    {
        private readonly OnoTuning _tuning = new OnoTuning();

        [Test]
        public void Watched_OnlyInViewWithAClearLineAndWithinSight()
        {
            Assert.That(OnoSight.IsWatched(true, true, 12f, 20f), Is.True, "in view, clear, near");
            Assert.That(OnoSight.IsWatched(false, true, 12f, 20f), Is.False, "outside the frustum: it moves");
            Assert.That(OnoSight.IsWatched(true, false, 12f, 20f), Is.False, "behind a wall: it moves");
            Assert.That(OnoSight.IsWatched(true, true, 25f, 20f), Is.False, "beyond what the fog lets through: it moves");
            Assert.That(OnoSight.IsWatched(true, true, 20f, 20f), Is.True, "at the edge of sight it is still seen");
        }

        [Test]
        public void Range_ByDayIsTheFog()
        {
            Assert.That(OnoSight.Range(80f, 0f, 0f, false, _tuning), Is.EqualTo(80f).Within(1e-4f));
            Assert.That(OnoSight.Range(18f, 0f, 0f, true, _tuning), Is.EqualTo(18f).Within(1e-4f), "a flashlight does not see through fog");
        }

        [Test]
        public void Range_AtNightIsShortUnlessTheBeamIsOnIt()
        {
            float dark = OnoSight.Range(60f, 1f, 0f, false, _tuning);
            Assert.That(dark, Is.EqualTo(_tuning.UnlitSight).Within(1e-4f));

            float lit = OnoSight.Range(60f, 1f, 0f, true, _tuning);
            Assert.That(lit, Is.EqualTo(_tuning.BeamReach).Within(1e-4f));

            float thickFog = OnoSight.Range(7f, 1f, 0f, true, _tuning);
            Assert.That(thickFog, Is.EqualTo(7f).Within(1e-4f), "the beam never reaches past the fog");

            float dusk = OnoSight.Range(60f, 0.3f, 0f, false, _tuning);
            Assert.That(dusk, Is.LessThan(60f).And.GreaterThan(_tuning.UnlitSight));
        }

        [Test]
        public void Range_LightningShowsItAsFarAsTheFogAllows()
        {
            Assert.That(OnoSight.Range(45f, 1f, 0.8f, false, _tuning), Is.EqualTo(45f).Within(1e-4f));
            Assert.That(OnoSight.Range(45f, 1f, 0.1f, false, _tuning), Is.EqualTo(_tuning.UnlitSight).Within(1e-4f));
        }

        [Test]
        public void InCone_FollowsTheSpotAngleAndRange()
        {
            Vector3 origin = Vector3.zero;
            Vector3 forward = Vector3.forward;
            Assert.That(OnoSight.InCone(origin, forward, new Vector3(0f, 0f, 10f), 26f, 26f), Is.True);
            Assert.That(OnoSight.InCone(origin, forward, new Vector3(0f, 0f, 30f), 26f, 26f), Is.False, "out of range");
            Assert.That(OnoSight.InCone(origin, forward, new Vector3(10f, 0f, 10f), 26f, 26f), Is.False, "45 degrees off a 26 degree half-angle");
            Assert.That(OnoSight.InCone(origin, forward, new Vector3(4f, 0f, 10f), 26f, 26f), Is.True, "22 degrees off");
            Assert.That(OnoSight.InCone(origin, forward, new Vector3(0f, 0f, -5f), 26f, 26f), Is.False, "behind");
        }

        [Test]
        public void OnScreen_NeedsTheFrontAndTheViewport()
        {
            Assert.That(OnoSight.OnScreen(new Vector3(0.5f, 0.5f, 10f), 0f), Is.True);
            Assert.That(OnoSight.OnScreen(new Vector3(0.5f, 0.5f, -10f), 0f), Is.False, "behind the camera");
            Assert.That(OnoSight.OnScreen(new Vector3(1.01f, 0.5f, 10f), 0f), Is.False);
            Assert.That(OnoSight.OnScreen(new Vector3(1.01f, 0.5f, 10f), 0.02f), Is.True, "within the margin");
            Assert.That(OnoSight.OnScreen(new Vector3(0.5f, -0.2f, 10f), 0.02f), Is.False);
        }
    }
}
