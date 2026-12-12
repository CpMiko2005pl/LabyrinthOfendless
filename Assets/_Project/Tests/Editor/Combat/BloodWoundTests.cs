using LabyrinthOfEndless.Combat;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Combat
{
    /// <summary>A wound bleeds after blows and bullets, drops fall as the wounded walks, a bandage or deep water ends the trail (DESIGN.md 4.3).</summary>
    public sealed class BloodWoundTests
    {
        [Test]
        public void BlowsAndBullets_OpenAWound_FallsDoNot()
        {
            var wound = new BloodWound();
            wound.Hurt(30f, DamageKind.Fall);
            Assert.That(wound.IsBleeding, Is.False);

            wound.Hurt(10f, DamageKind.Melee);
            Assert.That(wound.IsBleeding, Is.True);
            float light = wound.Severity;

            wound.Hurt(40f, DamageKind.Bullet);
            Assert.That(wound.Severity, Is.GreaterThan(light));
            Assert.That(wound.Severity, Is.AtMost(1f));
        }

        [Test]
        public void TheFirstDropFalls_RightWhereTheBlowLanded()
        {
            var wound = new BloodWound();
            wound.Hurt(10f, DamageKind.Melee);
            Assert.That(wound.Tick(0.01f, 0f), Is.True);
        }

        [Test]
        public void Walking_LaysDropsEverySpacing_CloserForAWorseWound()
        {
            int light = DropsOver(10f, 50f);
            int heavy = DropsOver(80f, 50f);

            Assert.That(light, Is.InRange(15, 23), "about one per 2.6 m over 50 m, plus the first");
            Assert.That(heavy, Is.GreaterThan(light * 1.6f));
        }

        [Test]
        public void StandingStill_StillLetsADropFallNowAndThen()
        {
            var wound = new BloodWound();
            wound.Hurt(20f, DamageKind.Melee);
            wound.Tick(0.01f, 0f);

            int drops = 0;
            for (int i = 0; i < 300; i++)
            {
                drops += wound.Tick(0.1f, 0f) ? 1 : 0;
            }

            Assert.That(drops, Is.InRange(2, 10), "30 s standing");
        }

        [Test]
        public void TheWound_ClosesSlowlyOnItsOwn()
        {
            var wound = new BloodWound();
            wound.Hurt(BloodWound.HeavyDamage, DamageKind.Melee);
            wound.Tick(60f, 0f);
            Assert.That(wound.IsBleeding, Is.True, "a minute later");

            wound.Tick(BloodWound.ClotTime, 0f);
            Assert.That(wound.IsBleeding, Is.False);
            Assert.That(wound.Tick(1f, 10f), Is.False);
        }

        [Test]
        public void ABandage_StopsTheBleeding_AndEndsTheTrail()
        {
            var trail = new BloodTrail();
            var bleeding = new BloodBleeding(trail);
            bleeding.Wound.Hurt(30f, DamageKind.Melee);
            Walk(bleeding, trail, 0f, 10f, 0f);
            int before = trail.Count;

            bleeding.Dress();
            Assert.That(bleeding.Wound.IsBleeding, Is.False);
            Walk(bleeding, trail, 10f, 30f, 0f);
            Assert.That(trail.Count, Is.EqualTo(before), "no drops after the bandage");

            bleeding.Wound.Hurt(30f, DamageKind.Melee);
            Walk(bleeding, trail, 30f, 32f, 0f);
            Assert.That(trail.SegmentOf(trail.NextSequence - 1), Is.Not.EqualTo(trail.SegmentOf(before - 1)),
                "a new wound starts a new trail");
        }

        [Test]
        public void DeepWater_BreaksTheTrail_ShallowWaterOnlySwallowsTheDrops()
        {
            var trail = new BloodTrail();
            var bleeding = new BloodBleeding(trail);
            bleeding.Wound.Hurt(BloodWound.HeavyDamage, DamageKind.Melee);

            Walk(bleeding, trail, 0f, 10f, 0f);
            int dry = trail.Count;
            Walk(bleeding, trail, 10f, 20f, 0.1f);
            Assert.That(trail.Count, Is.EqualTo(dry), "drops falling into water are lost");
            Walk(bleeding, trail, 20f, 30f, 0f);
            Assert.That(trail.SegmentOf(trail.NextSequence - 1), Is.EqualTo(trail.SegmentOf(0)), "shallow water keeps the trail");

            int beforeDeep = trail.NextSequence - 1;
            Walk(bleeding, trail, 30f, 34f, BloodBleeding.DeepWater + 0.05f);
            Walk(bleeding, trail, 34f, 44f, 0f);
            Assert.That(trail.SegmentOf(trail.NextSequence - 1), Is.Not.EqualTo(trail.SegmentOf(beforeDeep)), "deep water breaks it");
        }

        private static int DropsOver(float damage, float metres)
        {
            var wound = new BloodWound();
            wound.Hurt(damage, DamageKind.Melee);
            int drops = 0;
            for (float walked = 0f; walked < metres; walked += 0.1f)
            {
                drops += wound.Tick(0.05f, 0.1f) ? 1 : 0;
            }

            return drops;
        }

        // Walks along x from one point to another at 2 m/s, laying the drops that fall.
        private static void Walk(BloodBleeding bleeding, BloodTrail trail, float from, float to, float depth)
        {
            for (float x = from; x < to; x += 0.1f)
            {
                if (bleeding.Tick(0.05f, 0.1f, depth))
                {
                    trail.Add(new Vector3(x, 0f, 0f), Vector3.up, 0.2f, 0);
                }
            }
        }
    }
}
