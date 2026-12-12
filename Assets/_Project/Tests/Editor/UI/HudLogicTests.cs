using LabyrinthOfEndless.UI;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    /// <summary>The depth score and the wound vignette, without any UI objects.</summary>
    public sealed class HudLogicTests
    {
        [TestCase(0, "00:00:00")]
        [TestCase(59.99, "00:00:59")]
        [TestCase(3661, "01:01:01")]
        [TestCase(90000, "25:00:00")]
        public void Summary_ShowsElapsedTimeWithoutWrappingDays(double seconds, string expected)
        {
            Assert.That(RunMenu.FormatDuration(seconds), Is.EqualTo(expected));
        }

        [Test]
        public void Depth_KeepsTheBestValue_AndIgnoresGoingBack()
        {
            var record = new DepthRecord();

            record.Record(-20f);
            Assert.That(record.Best, Is.Zero, "behind the start does not count");

            record.Record(37.6f);
            record.Record(12f);

            Assert.That(record.Best, Is.EqualTo(37.6f));
            Assert.That(DepthRecord.Format(record.Best), Is.EqualTo("37 m"));
        }

        [Test]
        public void Depth_OnlyFormatsOnWholeMetreChanges()
        {
            int displayed = 0;
            Assert.That(DepthRecord.ChangedText(0.99f, ref displayed), Is.Null);
            Assert.That(DepthRecord.ChangedText(137f, ref displayed), Is.EqualTo("137 m"));
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                DepthRecord.ChangedText(137.9f, ref displayed);
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.Zero);
            Assert.That(DepthRecord.ChangedText(137.99f, ref displayed), Is.Null);
            Assert.That(DepthRecord.ChangedText(0f, ref displayed), Is.EqualTo("0 m"));
        }

        [Test]
        public void Depth_StartsAgainAfterReset()
        {
            var record = new DepthRecord();
            record.Record(120f);

            record.Reset();

            Assert.That(record.Best, Is.Zero);
            Assert.That(DepthRecord.Format(-5f), Is.EqualTo("0 m"));
        }

        [Test]
        public void Wounds_AreInvisibleWhileHealthy_AndGrowAsHealthDrops()
        {
            float Alpha(float health)
            {
                var wounds = new HealthFeedback();
                wounds.Tick(0.016f, health);
                return wounds.Alpha;
            }

            Assert.That(Alpha(1f), Is.Zero);
            Assert.That(Alpha(HealthFeedback.WoundsStartAt + 0.01f), Is.Zero);
            Assert.That(Alpha(0.5f), Is.GreaterThan(0f));
            Assert.That(Alpha(0.35f), Is.GreaterThan(Alpha(0.5f)));
        }

        [Test]
        public void AHit_Flashes_ThenFades()
        {
            var wounds = new HealthFeedback();
            wounds.OnDamage(40f, 100f);
            wounds.Tick(0.016f, 1f);
            float flash = wounds.Alpha;

            for (int i = 0; i < 100; i++)
            {
                wounds.Tick(0.02f, 1f);
            }

            Assert.That(flash, Is.GreaterThan(0.4f));
            Assert.That(wounds.Alpha, Is.Zero);
        }
    }
}
