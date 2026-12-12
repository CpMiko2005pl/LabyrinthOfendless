using LabyrinthOfEndless.Combat;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Combat
{
    /// <summary>The trail of drops: capacity, drying, rain, origin shift, segments and walking it (DESIGN.md 4.3).</summary>
    public sealed class BloodTrailTests
    {
        [Test]
        public void HoldsAtMostSixtyDrops_TheOldestGivesWay()
        {
            var trail = new BloodTrail();
            for (int i = 0; i < BloodTrail.Capacity + 5; i++)
            {
                Lay(trail, i);
            }

            Assert.That(trail.Count, Is.EqualTo(BloodTrail.Capacity));
            Assert.That(trail.FirstSequence, Is.EqualTo(5));
            Assert.That(trail.PositionOf(5).x, Is.EqualTo(5f));
            Assert.That(trail.PositionOf(trail.NextSequence - 1).x, Is.EqualTo(BloodTrail.Capacity + 4f));
        }

        [Test]
        public void DropsDryAway_AfterSomeMinutes_AndSoonerInRain()
        {
            var dry = new BloodTrail();
            var wet = new BloodTrail();
            Lay(dry, 0);
            Lay(wet, 0);

            dry.Tick(BloodTrail.DryLifetime * 0.5f, 0f);
            wet.Tick(BloodTrail.DryLifetime * 0.5f, 1f);
            Assert.That(dry.Count, Is.EqualTo(1), "half a lifetime in dry weather");
            Assert.That(wet.Count, Is.EqualTo(0), "heavy rain washes it away");

            dry.Tick(BloodTrail.DryLifetime * 0.51f, 0f);
            Assert.That(dry.Count, Is.EqualTo(0));
            Assert.That(BloodTrail.DryLifetime, Is.InRange(120f, 600f), "a few minutes");
        }

        [Test]
        public void OlderDropsDryFirst()
        {
            var trail = new BloodTrail();
            Lay(trail, 0);
            trail.Tick(BloodTrail.DryLifetime * 0.6f, 0f);
            Lay(trail, 1);
            trail.Tick(BloodTrail.DryLifetime * 0.5f, 0f);

            Assert.That(trail.Count, Is.EqualTo(1));
            Assert.That(trail.PositionOf(trail.FirstSequence).x, Is.EqualTo(1f));
        }

        [Test]
        public void OriginShift_MovesEveryDrop()
        {
            var trail = new BloodTrail();
            Lay(trail, 0);
            Lay(trail, 2);
            int version = trail.Version;

            trail.Shift(new Vector3(-100f, 0f, 50f));

            Assert.That(trail.PositionOf(0), Is.EqualTo(new Vector3(-100f, 0f, 50f)));
            Assert.That(trail.PositionOf(1), Is.EqualTo(new Vector3(-98f, 0f, 50f)));
            Assert.That(trail.Version, Is.GreaterThan(version), "the view rebuilds");
        }

        [Test]
        public void FreshestDropNearby_IsFound_FarOnesAreNot()
        {
            var trail = new BloodTrail();
            for (int i = 0; i < 10; i++)
            {
                Lay(trail, i * 2);
            }

            Assert.That(trail.TryFindFreshestNear(new Vector3(4f, 0f, 1f), 5f, out int sequence), Is.True);
            Assert.That(sequence, Is.EqualTo(4), "x = 8 is the freshest within 5 m of x = 4");
            Assert.That(trail.TryFindFreshestNear(new Vector3(60f, 0f, 0f), 5f, out _), Is.False);
            Assert.That(trail.TryFindFreshestNear(new Vector3(4f, 5f, 0f), 5f, out _), Is.False, "a floor apart");
        }

        [Test]
        public void Walking_CoversAStride_AndStopsAtTheEndOfTheTrail()
        {
            var trail = new BloodTrail();
            for (int i = 0; i < 6; i++)
            {
                Lay(trail, i * 2);
            }

            int sequence = 0;
            Assert.That(trail.TryWalk(ref sequence, 5f, out Vector3 point), Is.True);
            Assert.That(sequence, Is.EqualTo(3));
            Assert.That(point.x, Is.EqualTo(6f));

            Assert.That(trail.TryWalk(ref sequence, 5f, out point), Is.True);
            Assert.That(sequence, Is.EqualTo(5), "the last drop");
            Assert.That(trail.TryWalk(ref sequence, 5f, out _), Is.False, "nothing beyond it");
        }

        [Test]
        public void ABreak_EndsTheSegment_SoTheWalkStopsThere()
        {
            var trail = new BloodTrail();
            Lay(trail, 0);
            Lay(trail, 2);
            trail.Break();
            trail.Break();
            Lay(trail, 30);
            Lay(trail, 32);

            Assert.That(trail.SegmentOf(1), Is.Not.EqualTo(trail.SegmentOf(2)));
            Assert.That(trail.SegmentOf(2), Is.EqualTo(trail.SegmentOf(3)), "one break, one new segment");

            int sequence = 0;
            Assert.That(trail.TryWalk(ref sequence, 100f, out Vector3 point), Is.True);
            Assert.That(sequence, Is.EqualTo(1));
            Assert.That(point.x, Is.EqualTo(2f));
            Assert.That(trail.TryWalk(ref sequence, 100f, out _), Is.False, "the water took the rest");
        }

        [Test]
        public void AWalkFromADriedDrop_Fails()
        {
            var trail = new BloodTrail();
            Lay(trail, 0);
            trail.Tick(BloodTrail.DryLifetime, 0f);
            Lay(trail, 2);

            int sequence = 0;
            Assert.That(trail.TryWalk(ref sequence, 5f, out _), Is.False);
        }

        [Test]
        public void Clear_RemovesEverything_AndNumbersKeepGrowing()
        {
            var trail = new BloodTrail();
            Lay(trail, 0);
            Lay(trail, 1);
            trail.Clear();
            Assert.That(trail.Count, Is.EqualTo(0));

            Lay(trail, 5);
            Assert.That(trail.FirstSequence, Is.EqualTo(2));
            Assert.That(trail.Contains(0), Is.False);
        }

        private static void Lay(BloodTrail trail, float x)
        {
            trail.Add(new Vector3(x, 0f, 0f), Vector3.up, 0.2f, 0);
        }
    }
}
