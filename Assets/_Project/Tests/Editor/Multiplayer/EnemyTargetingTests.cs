using LabyrinthOfEndless.Enemies;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Multiplayer
{
    public sealed class EnemyTargetingTests
    {
        [Test]
        public void OnePlayer_IsTheTargetWheneverVisibleOrAlive()
        {
            Assert.AreEqual(0, EnemyTargeting.PickVisible(-1, new[] { true }, new[] { 30f }, 1));
            Assert.AreEqual(-1, EnemyTargeting.PickVisible(0, new[] { false }, new[] { 30f }, 1));
            Assert.AreEqual(0, EnemyTargeting.PickFallback(-1, new[] { true }, new[] { 300f }, 1));
            Assert.AreEqual(-1, EnemyTargeting.PickFallback(0, new[] { false }, new[] { float.PositiveInfinity }, 1));
            Assert.AreEqual(0, EnemyTargeting.PickHeard(new[] { true }, new[] { 12f }, 1));
        }

        [Test]
        public void TwoPlayers_NearestVisibleIsChosen_ThenKeptAgainstASlightlyCloserOne()
        {
            Assert.AreEqual(1, EnemyTargeting.PickVisible(-1, new[] { true, true }, new[] { 20f, 8f }, 2));
            Assert.AreEqual(0, EnemyTargeting.PickVisible(0, new[] { true, true }, new[] { 10f, 7f }, 2), "a chase does not flip for a slightly closer player");
            Assert.AreEqual(1, EnemyTargeting.PickVisible(0, new[] { true, true }, new[] { 20f, 4f }, 2), "a much closer player takes over");
            Assert.AreEqual(1, EnemyTargeting.PickVisible(0, new[] { false, true }, new[] { 5f, 25f }, 2), "a lost target gives way to a visible one");
        }

        [Test]
        public void FourPlayers_FallbackKeepsTheChasedOneWhileAlive_ThenTheNearestLiving()
        {
            bool[] alive = { true, true, true, true };
            float[] distance = { 50f, 12f, 80f, 30f };
            Assert.AreEqual(2, EnemyTargeting.PickFallback(2, alive, distance, 4));

            alive[2] = false;
            distance[2] = float.PositiveInfinity;
            Assert.AreEqual(1, EnemyTargeting.PickFallback(2, alive, distance, 4));
            Assert.AreEqual(-1, EnemyTargeting.PickFallback(-1, new[] { false, false, false, false }, new[] { 1f, 1f, 1f, 1f }, 4));
        }

        [Test]
        public void FourPlayers_TheNearestSprinterIsHeard()
        {
            Assert.AreEqual(3, EnemyTargeting.PickHeard(new[] { true, false, true, true }, new[] { 18f, 2f, 22f, 9f }, 4));
            Assert.AreEqual(-1, EnemyTargeting.PickHeard(new[] { false, false, false, false }, new[] { 1f, 2f, 3f, 4f }, 4));
        }
    }
}
