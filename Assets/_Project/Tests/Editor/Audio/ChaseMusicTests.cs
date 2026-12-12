using LabyrinthOfEndless.Audio;
using LabyrinthOfEndless.Enemies;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Audio
{
    public sealed class ChaseMusicTests
    {
        [TestCase(EnemyState.Chase)]
        [TestCase(EnemyState.Attack)]
        public void ActivePlayerPursuit_UsesFullIntensity(EnemyState state)
        {
            Assert.That(ChaseMusic.IntensityFor(state, true, true, 0f), Is.EqualTo(1f));
        }

        [Test]
        public void LostSightDuringPursuit_RetainsReducedIntensity()
        {
            Assert.That(ChaseMusic.IntensityFor(EnemyState.Chase, true, false, 0f), Is.EqualTo(0.72f));
            Assert.That(ChaseMusic.IntensityFor(EnemyState.Stagger, true, false, 0f), Is.EqualTo(0.7f));
        }

        [Test]
        public void SearchAfterLosingPlayer_FadesBeforeSilence()
        {
            Assert.That(ChaseMusic.IntensityFor(EnemyState.Search, true, false, 0f), Is.EqualTo(0.45f));
            Assert.That(ChaseMusic.IntensityFor(EnemyState.Search, true, false, 9f), Is.EqualTo(0.225f).Within(0.001f));
            Assert.That(ChaseMusic.IntensityFor(EnemyState.Search, true, false, 18f), Is.Zero);
        }

        [Test]
        public void OtherEnemyStates_DoNotTriggerPursuitMusic()
        {
            Assert.That(ChaseMusic.IntensityFor(EnemyState.Chase, false, true, 0f), Is.Zero);
            Assert.That(ChaseMusic.IntensityFor(EnemyState.Wander, true, false, 0f), Is.Zero);
            Assert.That(ChaseMusic.IntensityFor(EnemyState.Search, false, false, 0f), Is.Zero);
        }
    }
}
