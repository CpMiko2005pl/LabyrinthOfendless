using LabyrinthOfEndless.Entity;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Entity
{
    public sealed class OnoRulesTests
    {
        private readonly OnoTuning _tuning = new OnoTuning();

        [Test]
        public void MayMove_OnlyUnwatchedAfterTheGrace()
        {
            Assert.That(OnoRules.MayMove(true, 10f, _tuning), Is.False, "watched: it stands perfectly still");
            Assert.That(OnoRules.MayMove(false, 0f, _tuning), Is.False, "not yet: no jitter at the edge of the view");
            Assert.That(OnoRules.MayMove(false, _tuning.UnwatchedGrace, _tuning), Is.True);
        }

        [Test]
        public void Speed_IsSlowerNearAndMuchFasterFar()
        {
            float near = OnoRules.Speed(5f, false, 0, _tuning);
            float mid = OnoRules.Speed(17.5f, false, 0, _tuning);
            float far = OnoRules.Speed(40f, false, 0, _tuning);
            Assert.That(near, Is.EqualTo(_tuning.NearSpeed).Within(1e-4f));
            Assert.That(mid, Is.EqualTo(_tuning.MidSpeed).Within(1e-4f));
            Assert.That(far, Is.EqualTo(_tuning.FarSpeed).Within(1e-4f));
            Assert.That(near, Is.GreaterThan(3.5f), "faster than the player's walk");
            Assert.That(near, Is.LessThan(6f), "slower than the player's sprint");
        }

        [Test]
        public void Speed_FirstEpisodeIsGentlerAndDepthFaster()
        {
            float usual = OnoRules.Speed(30f, false, 0, _tuning);
            Assert.That(OnoRules.Speed(30f, true, 0, _tuning), Is.EqualTo(usual * _tuning.FirstEpisodeSpeedScale).Within(1e-4f));
            Assert.That(OnoRules.Speed(30f, false, 3, _tuning), Is.GreaterThan(usual));
            Assert.That(OnoRules.Speed(30f, false, 50, _tuning), Is.EqualTo(OnoRules.Speed(30f, false, 5, _tuning)).Within(1e-4f), "capped");
        }

        [Test]
        public void Dread_RisesThroughTheAnnouncementAndWithNearness()
        {
            Assert.That(OnoRules.TargetDread(OnoPhase.Dormant, 0f, 5f, false, false, _tuning), Is.EqualTo(0f));
            Assert.That(OnoRules.TargetDread(OnoPhase.Announcing, 0f, float.PositiveInfinity, false, false, _tuning), Is.EqualTo(0f));
            Assert.That(OnoRules.TargetDread(OnoPhase.Announcing, 1f, float.PositiveInfinity, false, false, _tuning), Is.EqualTo(_tuning.AnnounceDread).Within(1e-4f));

            float far = OnoRules.TargetDread(OnoPhase.Stalking, 1f, 60f, false, true, _tuning);
            float middle = OnoRules.TargetDread(OnoPhase.Stalking, 1f, 20f, false, true, _tuning);
            float close = OnoRules.TargetDread(OnoPhase.Stalking, 1f, 3f, false, true, _tuning);
            Assert.That(far, Is.EqualTo(_tuning.AnnounceDread).Within(1e-4f));
            Assert.That(middle, Is.GreaterThan(far).And.LessThan(close));
            Assert.That(close, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Dread_StaysHighAtTheDoorAndFadesWhenItWithdraws()
        {
            Assert.That(OnoRules.TargetDread(OnoPhase.Stalking, 1f, 40f, true, true, _tuning), Is.EqualTo(_tuning.HideoutDread).Within(1e-4f));
            Assert.That(OnoRules.TargetDread(OnoPhase.Withdrawing, 1f, 10f, false, true, _tuning), Is.EqualTo(_tuning.LingerDread).Within(1e-4f));
            Assert.That(OnoRules.TargetDread(OnoPhase.Withdrawing, 1f, 10f, false, false, _tuning), Is.EqualTo(0f));
        }

        [Test]
        public void Cover_WaterNeedsTwentyCentimetres()
        {
            Assert.That(OnoRules.Cover(0.19f, false, false, 3f, false, 20f, _tuning), Is.EqualTo(OnoCover.None));
            Assert.That(OnoRules.Cover(0.2f, false, false, 3f, false, 20f, _tuning), Is.EqualTo(OnoCover.Water));
            Assert.That(OnoRules.Cover(0.5f, false, false, 3f, false, 3f, _tuning), Is.EqualTo(OnoCover.None), "too late when it is already close");
        }

        [Test]
        public void Cover_GrassNeedsCrouchedAndStill()
        {
            Assert.That(OnoRules.Cover(0f, true, true, 0.1f, false, 20f, _tuning), Is.EqualTo(OnoCover.Grass));
            Assert.That(OnoRules.Cover(0f, true, false, 0.1f, false, 20f, _tuning), Is.EqualTo(OnoCover.None), "standing");
            Assert.That(OnoRules.Cover(0f, true, true, 1.5f, false, 20f, _tuning), Is.EqualTo(OnoCover.None), "crawling along");
            Assert.That(OnoRules.Cover(0f, false, true, 0f, false, 20f, _tuning), Is.EqualTo(OnoCover.None), "no grass");
        }

        [Test]
        public void Cover_BarredHideoutAlwaysHolds()
        {
            Assert.That(OnoRules.Cover(0f, false, false, 2f, true, 2f, _tuning), Is.EqualTo(OnoCover.Hideout));
            Assert.That(OnoRules.LoseSeconds(OnoCover.Hideout, _tuning), Is.EqualTo(_tuning.HideoutWaitSeconds));
            Assert.That(OnoRules.LoseSeconds(OnoCover.None, _tuning), Is.EqualTo(float.PositiveInfinity));
        }

        [Test]
        public void TimeIsUp_AtDawnForANightEpisode()
        {
            Assert.That(OnoRules.TimeIsUp(true, 0.9f, 60f, _tuning), Is.False);
            Assert.That(OnoRules.TimeIsUp(true, _tuning.DawnDarkness - 0.01f, 60f, _tuning), Is.True);
            Assert.That(OnoRules.TimeIsUp(false, 0f, _tuning.DayEpisodeSeconds - 1f, _tuning), Is.False);
            Assert.That(OnoRules.TimeIsUp(false, 0f, _tuning.DayEpisodeSeconds, _tuning), Is.True);
            Assert.That(OnoRules.TimeIsUp(true, 1f, _tuning.MaxEpisodeSeconds, _tuning), Is.True);
        }

        [Test]
        public void Trail_IsLostAfterStayingHiddenLongEnough()
        {
            var trail = new OnoTrail();
            float step = 0.5f;
            for (float t = 0f; t < _tuning.WaterLoseSeconds - step * 1.5f; t += step)
            {
                Assert.That(trail.Tick(OnoCover.Water, step, true, _tuning), Is.False);
            }

            Assert.That(trail.Tick(OnoCover.Water, step * 2f, true, _tuning), Is.True);
            Assert.That(trail.Lost, Is.True);
        }

        [Test]
        public void Trail_DrainsOutOfCoverAndANoiseStartsItOver()
        {
            var trail = new OnoTrail();
            trail.Tick(OnoCover.Grass, 6f, true, _tuning);
            trail.Tick(OnoCover.None, 1f, true, _tuning);
            Assert.That(trail.Hidden, Is.EqualTo(4f).Within(1e-4f));
            trail.Disturb();
            Assert.That(trail.Hidden, Is.EqualTo(0f));
            Assert.That(trail.Tick(OnoCover.Grass, _tuning.GrassLoseSeconds - 0.1f, true, _tuning), Is.False);
            Assert.That(trail.Tick(OnoCover.Grass, 0.2f, true, _tuning), Is.True);
        }

        [Test]
        public void Trail_AtTheDoorCountsOnlyOnceItStandsThere()
        {
            var trail = new OnoTrail();
            trail.Tick(OnoCover.Hideout, 200f, false, _tuning);
            Assert.That(trail.Lost, Is.False);
            Assert.That(trail.Hidden, Is.EqualTo(0f));
            Assert.That(trail.Tick(OnoCover.Hideout, _tuning.HideoutWaitSeconds, true, _tuning), Is.True);
        }
    }
}
