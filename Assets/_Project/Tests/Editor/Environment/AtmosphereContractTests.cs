using LabyrinthOfEndless.Core;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Environment
{
    /// <summary>The contract between the environment and gameplay in Core.</summary>
    public sealed class AtmosphereContractTests
    {
        [SetUp]
        public void SetUp()
        {
            Atmosphere.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            Atmosphere.Reset();
        }

        [Test]
        public void WithoutAnEnvironment_ItIsAClearDay()
        {
            Assert.That(Atmosphere.TimeOfDay, Is.EqualTo(0.5f));
            Assert.That(Atmosphere.Darkness, Is.EqualTo(0f));
            Assert.That(Atmosphere.VisibilityRange, Is.EqualTo(Atmosphere.ClearVisibilityRange));
            Assert.That(Atmosphere.ClockPaused, Is.False);
        }

        [Test]
        public void Publish_KeepsTheValuesInRange()
        {
            Atmosphere.Publish(1.25f, 3f, -5f, true);

            Assert.That(Atmosphere.TimeOfDay, Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(Atmosphere.Darkness, Is.EqualTo(1f));
            Assert.That(Atmosphere.VisibilityRange, Is.EqualTo(0f));
            Assert.That(Atmosphere.ClockPaused, Is.True);
        }

        [Test]
        public void ATimeRequest_IsTakenOnce()
        {
            Atmosphere.RequestTime(Atmosphere.TimePreset.Dusk);

            Assert.That(Atmosphere.TryTakeTimeRequest(out float time), Is.True);
            Assert.That(time, Is.EqualTo(Atmosphere.TimeOf(Atmosphere.TimePreset.Dusk)));
            Assert.That(Atmosphere.TryTakeTimeRequest(out _), Is.False);
        }

        [Test]
        public void ATimeRequest_WrapsAroundTheDay()
        {
            Atmosphere.RequestTime(-0.25f);

            Assert.That(Atmosphere.TryTakeTimeRequest(out float time), Is.True);
            Assert.That(time, Is.EqualTo(0.75f).Within(1e-5f));
        }

        [Test]
        public void FogAndClockRequests_AreTakenOnce()
        {
            Atmosphere.RequestFog(Atmosphere.FogPreset.Thick);
            Atmosphere.RequestClockPaused(true);

            Assert.That(Atmosphere.TryTakeFogRequest(out Atmosphere.FogPreset preset), Is.True);
            Assert.That(preset, Is.EqualTo(Atmosphere.FogPreset.Thick));
            Assert.That(Atmosphere.TryTakeFogRequest(out _), Is.False);

            Assert.That(Atmosphere.TryTakeClockRequest(out bool paused), Is.True);
            Assert.That(paused, Is.True);
            Assert.That(Atmosphere.TryTakeClockRequest(out _), Is.False);
        }

        [Test]
        public void ThePresets_AreInTheOrderOfTheDay()
        {
            Assert.That(Atmosphere.TimeOf(Atmosphere.TimePreset.Dawn), Is.LessThan(Atmosphere.TimeOf(Atmosphere.TimePreset.Day)));
            Assert.That(Atmosphere.TimeOf(Atmosphere.TimePreset.Day), Is.LessThan(Atmosphere.TimeOf(Atmosphere.TimePreset.Dusk)));
            Assert.That(Atmosphere.TimeOf(Atmosphere.TimePreset.Night), Is.EqualTo(0f));
        }
    }
}
