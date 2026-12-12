using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    /// <summary>The enemy wanders, chases what it sees, swings in reach, searches, gives up and dies (DESIGN.md 5).</summary>
    public sealed class EnemyStateMachineTests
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
        public void StartsIdle_ThenWandersNearHome_AndRestsAtTheWaypoint()
        {
            EnemyStateMachine machine = Create();
            Assert.That(machine.State, Is.EqualTo(EnemyState.Idle));

            machine.Tick(Calm(), _config.MaxIdleTime + 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Wander));
            Assert.That(machine.Destination, Is.EqualTo(new Vector3(_config.WanderRadius, 0f, 0f)));

            EnemySenses arrived = Calm();
            arrived.ReachedDestination = true;
            machine.Tick(arrived, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Idle));
        }

        [Test]
        public void ASearchRoundADeadAlly_LastsLongerThanOneAfterANoise()
        {
            EnemyStateMachine machine = Create();
            machine.SearchAround(new Vector3(5f, 0f, 0f));
            Assert.That(machine.State, Is.EqualTo(EnemyState.Search));
            Assert.That(EnemyStateMachine.AllySearchDuration, Is.GreaterThan(_config.SearchDuration));

            machine.Tick(Calm(), _config.SearchDuration + 0.5f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Search), "still searching where the ally lies");

            machine.Tick(Calm(), EnemyStateMachine.AllySearchDuration - _config.SearchDuration);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Return), "about 20 s, then home");
        }

        [Test]
        public void SeeingThePlayer_StartsAChase_AndASwingOnceInRange()
        {
            EnemyStateMachine machine = Create();

            machine.Tick(Seeing(10f), 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Chase));
            Assert.That(machine.MoveTarget, Is.EqualTo(new Vector3(10f, 0f, 0f)));

            machine.Tick(Seeing(_config.AttackRange - 0.1f), 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Attack));

            machine.FinishAttack();
            Assert.That(machine.State, Is.EqualTo(EnemyState.Chase));
            machine.Tick(Seeing(1f), 0.01f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Chase), "a pause between swings");
            machine.Tick(Seeing(1f), _config.AttackCooldown);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Attack));
        }

        [Test]
        public void LosingSight_TurnsTheChaseIntoASearch_ThenTheEnemyGoesHome()
        {
            EnemyStateMachine machine = Create();
            machine.Tick(Seeing(10f), 0.1f);

            EnemySenses lost = Calm();
            lost.ReachedDestination = true;
            machine.Tick(lost, _config.LoseSightTime * 0.5f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Chase), "a short glimpse lost is not enough");

            machine.Tick(lost, _config.LoseSightTime);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Search));
            Assert.That(machine.PointOfInterest, Is.EqualTo(new Vector3(10f, 0f, 0f)));

            machine.Tick(Calm(), _config.SearchDuration + 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Return));
            Assert.That(machine.Destination, Is.EqualTo(machine.Home));

            machine.Tick(lost, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Idle));
        }

        [Test]
        public void ANoise_IsCheckedOut_ThenSearchedAround()
        {
            EnemyStateMachine machine = Create();
            var noise = new Vector3(20f, 0f, 5f);

            EnemySenses heard = Calm();
            heard.HeardNoise = true;
            heard.NoisePosition = noise;
            machine.Tick(heard, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Investigate));
            Assert.That(machine.Destination, Is.EqualTo(noise));

            EnemySenses arrived = Calm();
            arrived.ReachedDestination = true;
            machine.Tick(arrived, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Search));
            Assert.That(machine.PointOfInterest, Is.EqualTo(noise));
        }

        [Test]
        public void AHit_Staggers_TurnsTowardTheShooter_AndDelaysTheNextSwing()
        {
            EnemyStateMachine machine = Create();
            var shooter = new Vector3(0f, 0f, 30f);

            EnemySenses hit = Calm();
            hit.Damaged = true;
            hit.DamageOrigin = shooter;
            machine.Tick(hit, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Stagger));
            Assert.That(machine.LastKnownTargetPosition, Is.EqualTo(shooter));

            machine.Tick(Calm(), _config.StaggerDuration);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Chase));
            Assert.That(machine.MoveTarget, Is.EqualTo(shooter));

            machine.Tick(Seeing(1f), 0.01f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Chase));
            machine.Tick(Seeing(1f), _config.AttackCooldown);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Attack));
        }

        [Test]
        public void ChasingPastTheLeash_GivesUp_AndIgnoresADistantPlayerForAWhile()
        {
            EnemyStateMachine machine = Create();
            machine.Tick(Seeing(10f), 0.1f);

            EnemySenses far = Seeing(10f);
            far.Position = new Vector3(_config.LeashRadius + 1f, 0f, 0f);
            machine.Tick(far, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Return));

            machine.Tick(far, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Return));

            EnemySenses close = Seeing(_config.AttackRange);
            close.Position = far.Position;
            machine.Tick(close, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Chase), "a player right next to it is fought anyway");
        }

        [Test]
        public void ThePlayersDeath_EndsTheChase()
        {
            EnemyStateMachine machine = Create();
            machine.Tick(Seeing(5f), 0.1f);

            machine.Tick(new EnemySenses { TargetAlive = false }, 0.1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Search));
        }

        [Test]
        public void TheDead_StayDead()
        {
            EnemyStateMachine machine = Create();
            machine.Kill();

            EnemySenses everything = Seeing(1f);
            everything.Damaged = true;
            everything.HeardNoise = true;
            machine.Tick(everything, 1f);
            Assert.That(machine.State, Is.EqualTo(EnemyState.Dead));
        }

        [Test]
        public void OriginShiftPreservesInvestigationAndChase()
        {
            var offset = new Vector3(-384f, 0f, 384f);
            var machine = Create();
            EnemySenses heard = Calm();
            heard.HeardNoise = true;
            heard.NoisePosition = new Vector3(12f, -0.6f, 5f);
            machine.Tick(heard, 0.1f);
            machine.Shift(offset);
            Assert.AreEqual(offset, machine.Home);
            Assert.AreEqual(heard.NoisePosition + offset, machine.Destination);
            Assert.AreEqual(machine.Destination, machine.PointOfInterest);
            Assert.AreEqual(EnemyState.Investigate, machine.State);

            machine = Create();
            machine.Tick(Seeing(10f), 0.1f);
            Vector3 origin = machine.ChaseOrigin;
            Vector3 target = machine.MoveTarget;
            machine.Shift(offset);
            EnemySenses lost = Calm();
            lost.Position = offset;
            machine.Tick(lost, 0.1f);
            Assert.AreEqual(EnemyState.Chase, machine.State);
            Assert.AreEqual(origin + offset, machine.ChaseOrigin);
            Assert.AreEqual(target + offset, machine.MoveTarget);
            machine.Shift(-offset);
            Assert.AreEqual(target, machine.MoveTarget);
        }

        private EnemyStateMachine Create()
        {
            return new EnemyStateMachine(_config, Vector3.zero, 1, (centre, radius) => centre + new Vector3(radius, 0f, 0f));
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
