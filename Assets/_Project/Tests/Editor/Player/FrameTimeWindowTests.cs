using LabyrinthOfEndless.Core;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Player
{
    /// <summary>The aggregation behind the player build's fps.csv frame log.</summary>
    public sealed class FrameTimeWindowTests
    {
        [Test]
        public void EmptyWindow_ReportsZero()
        {
            var window = new FrameTimeWindow();

            Assert.That(window.IsFull, Is.False);
            Assert.That(window.MeanMilliseconds, Is.EqualTo(0d));
            Assert.That(window.P99Milliseconds, Is.EqualTo(0d));
        }

        [Test]
        public void Mean_AveragesTheWindowInMilliseconds()
        {
            var window = new FrameTimeWindow();
            window.Add(0.010f);
            window.Add(0.020f);
            window.Add(0.030f);

            Assert.That(window.MeanMilliseconds, Is.EqualTo(20d).Within(0.001d));
        }

        [Test]
        public void P99_IsTheNearestRankValue_NotTheMean()
        {
            var window = new FrameTimeWindow();
            for (int i = 0; i < FrameTimeWindow.Capacity - 1; i++) window.Add(0.010f);
            window.Add(0.100f);

            Assert.That(window.IsFull, Is.True);
            Assert.That(window.P99Milliseconds, Is.EqualTo(100d).Within(0.001d),
                "rank ceil(0.99 * 60) = 60, so the single 100 ms spike is the p99.");
            Assert.That(window.MeanMilliseconds, Is.EqualTo(11.5d).Within(0.001d));
        }

        [Test]
        public void Window_IgnoresExtraFrames_AndResetEmptiesIt()
        {
            var window = new FrameTimeWindow();
            for (int i = 0; i < FrameTimeWindow.Capacity + 10; i++) window.Add(0.016f);

            Assert.That(window.Count, Is.EqualTo(FrameTimeWindow.Capacity));

            window.Reset();

            Assert.That(window.Count, Is.EqualTo(0));
            Assert.That(window.IsFull, Is.False);
        }
    }
}
