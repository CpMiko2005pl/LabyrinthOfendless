using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    /// <summary>A hunter that lost the player picks up the blood trail, follows it and searches where it breaks off (DESIGN.md 4.3).</summary>
    public sealed class BloodTrackingTests
    {
        private EnemyConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<EnemyConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void Searching_WithAFreshDropNearby_TurnsIntoTracking()
        {
            EnemyStateMachine machine = Searching();

            EnemySenses scent = Calm();
            scent.ScentAvailable = true;
            scent.ScentPosition = new Vector3(5f, 0f, 3f);
            machine.Tick(scent, 0.1f);

            Assert.That(machine.State, Is.EqualTo(EnemyState.Track));
            Assert.That(machine.Destination, Is.EqualTo(new Vector3(5f, 0f, 3f)));
            Assert.That(machine.IsMoving, Is.True);
        }

        [Test]
        public void Tracking_TakesStretchAfterStretch_ThenSearchesWhereTheTrailEnds()
        {
            EnemyStateMachine machine = Tracking(new Vector3(5f, 0f, 0f));

            EnemySenses next = Calm();
            next.ReachedDestination = true;
            next.ScentAvailable = true;
            next.ScentPosition = new Vector3(11f, 0f, 0f);
            next.Position = new Vector3(5f, 0f, 0f);
            machine.Tick(next, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Track));
            Assert.That(machine.Destination, Is.EqualTo(new Vector3(11f, 0f, 0f)));

            EnemySenses end = Calm();
            end.ReachedDestination = true;
            end.Position = new Vector3(11f, 0f, 0f);
            machine.Tick(end, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Search));
            Assert.That(machine.PointOfInterest, Is.EqualTo(new Vector3(11f, 0f, 0f)));
        }

        [Test]
        public void Tracking_SeeingThePlayer_StartsAChase()
        {
            EnemyStateMachine machine = Tracking(new Vector3(5f, 0f, 0f));
            machine.Tick(Seeing(12f), 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Chase));
        }

        [Test]
        public void Tracking_AStretchThatCannotBeReached_IsGivenUp()
        {
            EnemyStateMachine machine = Tracking(new Vector3(5f, 0f, 0f));
            for (int i = 0; i < 25; i++)
            {
                machine.Tick(Calm(), 1f);
            }

            Assert.That(machine.State, Is.Not.EqualTo(EnemyState.Track));
        }

        [Test]
        public void TheScent_LeadsAlongTheTrail_TowardsTheFreshestDrops()
        {
            BloodTrail trail = Line(0f, 30f, 2f);
            var scent = new BloodTrailScent();

            Assert.That(scent.Sniff(trail, EnemyState.Search, new Vector3(2f, 0f, 0f), false, out Vector3 first), Is.True);
            Assert.That(first.x, Is.GreaterThan(2f), "the freshest drop nearby, and a stride on from it");

            Vector3 at = first;
            int stretches = 0;
            while (scent.Sniff(trail, EnemyState.Track, at, true, out Vector3 next))
            {
                Assert.That(next.x, Is.GreaterThan(at.x));
                at = next;
                stretches++;
            }

            Assert.That(at.x, Is.EqualTo(28f), "to the newest drop");
            Assert.That(stretches, Is.InRange(2, 6));
        }

        [Test]
        public void TheScent_IsNotTakenUpAgain_AtADeadEnd()
        {
            BloodTrail trail = Line(0f, 10f, 2f);
            var scent = new BloodTrailScent();

            Assert.That(scent.Sniff(trail, EnemyState.Search, new Vector3(8f, 0f, 0f), false, out Vector3 at), Is.True);
            while (scent.Sniff(trail, EnemyState.Track, at, true, out Vector3 next))
            {
                at = next;
            }

            Assert.That(scent.Sniff(trail, EnemyState.Search, at, false, out _), Is.False, "already followed to its end");

            trail.Add(new Vector3(10f, 0f, 0f), Vector3.up, 0.2f, 0);
            Assert.That(scent.Sniff(trail, EnemyState.Search, at, false, out _), Is.True, "a fresh drop is news");
        }

        [Test]
        public void TheScent_StopsWhereWaterBrokeTheTrail()
        {
            BloodTrail trail = Line(0f, 10f, 2f);
            trail.Break();
            trail.Add(new Vector3(14f, 0f, 0f), Vector3.up, 0.2f, 0);
            trail.Add(new Vector3(16f, 0f, 0f), Vector3.up, 0.2f, 0);
            var scent = new BloodTrailScent();

            Assert.That(scent.Sniff(trail, EnemyState.Search, new Vector3(1f, 0f, 0f), false, out Vector3 at), Is.True);
            while (scent.Sniff(trail, EnemyState.Track, at, true, out Vector3 next))
            {
                at = next;
            }

            Assert.That(at.x, Is.EqualTo(8f), "the last drop before the water");
        }

        [Test]
        public void Nothing_IsSniffedOutsideSearchAndTrack_OrWithoutATrail()
        {
            BloodTrail trail = Line(0f, 10f, 2f);
            var scent = new BloodTrailScent();
            Assert.That(scent.Sniff(trail, EnemyState.Wander, Vector3.zero, true, out _), Is.False);
            Assert.That(scent.Sniff(trail, EnemyState.Chase, Vector3.zero, true, out _), Is.False);
            Assert.That(scent.Sniff(null, EnemyState.Search, Vector3.zero, true, out _), Is.False);
            Assert.That(scent.Sniff(new BloodTrail(), EnemyState.Search, Vector3.zero, true, out _), Is.False);
        }

        private EnemyStateMachine Searching()
        {
            var machine = new EnemyStateMachine(_config, Vector3.zero, 1, (centre, radius) => centre + new Vector3(radius, 0f, 0f));
            EnemySenses noise = Calm();
            noise.HeardNoise = true;
            noise.NoisePosition = new Vector3(3f, 0f, 0f);
            machine.Tick(noise, 0.1f);

            EnemySenses there = Calm();
            there.ReachedDestination = true;
            machine.Tick(there, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Search));
            return machine;
        }

        private EnemyStateMachine Tracking(Vector3 point)
        {
            EnemyStateMachine machine = Searching();
            EnemySenses scent = Calm();
            scent.ScentAvailable = true;
            scent.ScentPosition = point;
            machine.Tick(scent, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Track));
            return machine;
        }

        private static BloodTrail Line(float from, float to, float step)
        {
            var trail = new BloodTrail();
            for (float x = from; x < to; x += step)
            {
                trail.Add(new Vector3(x, 0f, 0f), Vector3.up, 0.2f, 0);
            }

            return trail;
        }

        private static EnemySenses Calm()
        {
            return new EnemySenses { TargetAlive = true, TargetDistance = 100f };
        }

        private static EnemySenses Seeing(float distance)
        {
            return new EnemySenses
            {
                TargetAlive = true,
                TargetVisible = true,
                TargetDistance = distance,
                TargetPosition = new Vector3(distance, 0f, 0f),
            };
        }
    }
}
