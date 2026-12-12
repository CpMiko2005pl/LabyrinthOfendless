using LabyrinthOfEndless.Player;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Player
{
    public sealed class WadingTests
    {
        [TestCase(0f, 1f)]
        [TestCase(.12f, .884615f)]
        [TestCase(.32f, .692308f)]
        [TestCase(.52f, .5f)]
        [TestCase(1f, .5f)]
        public void CisternStepsReduceSpeedProgressively(float depth, float expected)
        {
            Assert.That(FirstPersonMotor.WadingMultiplier(depth), Is.EqualTo(expected).Within(.00001f));
        }
    }
}
