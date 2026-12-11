using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    /// <summary>Sight is a cone limited by range, sound carries less behind walls, and a blow reaches only in front.</summary>
    public sealed class EnemyPerceptionTests
    {
        private static readonly Vector3 Eye = new Vector3(0f, 1.6f, 0f);

        [Test]
        public void SightCone_SeesAhead_WithinRange_ButNotBehind()
        {
            Assert.That(EnemyPerception.InSightCone(Eye, Vector3.forward, new Vector3(3f, 1.6f, 10f), 120f, 28f), Is.True);
            Assert.That(EnemyPerception.InSightCone(Eye, Vector3.forward, new Vector3(0f, 1.6f, -5f), 120f, 28f), Is.False);
            Assert.That(EnemyPerception.InSightCone(Eye, Vector3.forward, new Vector3(0f, 1.6f, 40f), 120f, 28f), Is.False);
            Assert.That(EnemyPerception.InSightCone(Eye, Vector3.forward, new Vector3(0f, 1.6f, -5f), 360f, 28f), Is.True, "an alerted enemy looks all around");
        }

        [Test]
        public void SightCone_IgnoresHeight_SoSomeoneUpOnRubbleIsStillAhead()
        {
            Assert.That(EnemyPerception.InSightCone(Eye, Vector3.forward, new Vector3(0f, 6f, 3f), 120f, 28f), Is.True);
        }

        [Test]
        public void Hearing_ReachesTheFullRadiusInTheOpen_AndLessBehindAWall()
        {
            Assert.That(EnemyPerception.CanHear(70f, 80f, false, 0.5f), Is.True);
            Assert.That(EnemyPerception.CanHear(70f, 80f, true, 0.5f), Is.False);
            Assert.That(EnemyPerception.CanHear(35f, 80f, true, 0.5f), Is.True);
            Assert.That(EnemyPerception.CanHear(1f, 0f, false, 0.5f), Is.False, "silence is never heard");
        }

        [Test]
        public void Blow_ReachesOnlyInFront_AndWithinReach()
        {
            Assert.That(EnemyPerception.InReach(Vector3.zero, Vector3.forward, new Vector3(0.4f, 0f, 1.5f), 1.9f, 60f), Is.True);
            Assert.That(EnemyPerception.InReach(Vector3.zero, Vector3.forward, new Vector3(1.5f, 0f, 0f), 1.9f, 60f), Is.False);
            Assert.That(EnemyPerception.InReach(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, 2.5f), 1.9f, 60f), Is.False);
        }

        [Test]
        public void SpawnSpread_TakesTheNearestPoint_TheFarthest_AndEvenStepsBetween()
        {
            Assert.That(EnemyBootstrap.SpreadIndices(5, 41), Is.EqualTo(new[] { 0, 10, 20, 30, 40 }));
            Assert.That(EnemyBootstrap.SpreadIndices(6, 3), Is.EqualTo(new[] { 0, 1, 2 }), "never more enemies than points");
            Assert.That(EnemyBootstrap.SpreadIndices(1, 10), Is.EqualTo(new[] { 0 }));
            Assert.That(EnemyBootstrap.SpreadIndices(0, 10), Is.Empty);
        }
    }
}
