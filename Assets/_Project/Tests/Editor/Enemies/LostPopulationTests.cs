using LabyrinthOfEndless.Enemies;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    public sealed class LostPopulationTests
    {
        [Test]
        public void OnlyLivingResidentsReturnAfterUnloading()
        {
            var population = new LostPopulation();
            Assert.IsTrue(population.TryReserve(42));
            Assert.IsFalse(population.TryReserve(42));
            population.Release(42);
            Assert.IsTrue(population.TryReserve(42));
            population.Kill(42);
            population.Release(42);
            Assert.IsFalse(population.TryReserve(42));
            population.Clear();
            Assert.IsTrue(population.TryReserve(42));
        }

        [Test]
        public void DepthScalesWithinLimits()
        {
            Assert.AreEqual(0, LostPopulation.Target(0, 3));
            Assert.AreEqual(6, LostPopulation.Target(6, -1));
            Assert.AreEqual(7, LostPopulation.Target(6, 1));
            Assert.AreEqual(8, LostPopulation.Target(6, 100));
            Assert.Greater(LostPopulation.Strength(1), LostPopulation.Strength(0));
            Assert.AreEqual(LostPopulation.Strength(8), LostPopulation.Strength(100));
        }
    }
}
