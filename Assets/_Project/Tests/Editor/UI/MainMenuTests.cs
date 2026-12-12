using LabyrinthOfEndless.UI;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    public sealed class MainMenuTests
    {
        [TestCase("0", 0)]
        [TestCase("-2147483648", int.MinValue)]
        [TestCase("2147483647", int.MaxValue)]
        public void ExplicitSeedIsPreserved(string input, int expected)
        {
            Assert.IsTrue(MainMenu.TrySeed(input, out int seed));
            Assert.AreEqual(expected, seed);
        }

        [Test]
        public void OnlyEmptyInputRequestsRandomSeed()
        {
            Assert.IsTrue(MainMenu.TrySeed("", out _));
            Assert.IsFalse(MainMenu.TrySeed("-", out _));
            Assert.IsFalse(MainMenu.TrySeed("2147483648", out _));
        }
    }
}
