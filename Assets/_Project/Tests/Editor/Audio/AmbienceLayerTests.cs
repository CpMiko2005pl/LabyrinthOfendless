using LabyrinthOfEndless.Audio;
using LabyrinthOfEndless.Core;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Audio
{
    public sealed class AmbienceLayerTests
    {
        [Test]
        public void LandSelectsOnlyItsMatchingAmbienceLayer()
        {
            Assert.That(LandAmbience.WeightsFor(LandKind.OvergrownWalls), Is.EqualTo(Vector3.right));
            Assert.That(LandAmbience.WeightsFor(LandKind.MistyMarshes), Is.EqualTo(Vector3.up));
            Assert.That(LandAmbience.WeightsFor(LandKind.DeadForest), Is.EqualTo(Vector3.forward));
        }

        [Test]
        public void LandChangesBlendFromTheCurrentLayerToTheNewOne()
        {
            Vector3 from = LandAmbience.WeightsFor(LandKind.OvergrownWalls);
            Vector3 to = LandAmbience.WeightsFor(LandKind.MistyMarshes);

            Assert.That(LandAmbience.BlendWeights(from, to, 0f), Is.EqualTo(from));
            Assert.That(LandAmbience.BlendWeights(from, to, 1f), Is.EqualTo(to));
            Assert.That(LandAmbience.BlendWeights(from, to, 0.5f), Is.EqualTo((from + to) * 0.5f));
        }

        [Test]
        public void HeartbeatLayerStartsOnlyAfterDreadThreshold()
        {
            Assert.That(DreadAudio.DroneGain(0f), Is.Zero);
            Assert.That(DreadAudio.HeartbeatGain(0.59f), Is.Zero);
            Assert.That(DreadAudio.HeartbeatGain(0.6f), Is.Zero);
            Assert.That(DreadAudio.HeartbeatGain(0.8f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(DreadAudio.HeartbeatGain(1f), Is.EqualTo(1f));
            Assert.That(DreadAudio.HeartbeatGain(0f, 0.7f), Is.EqualTo(0.7f).Within(0.001f));
        }
    }
}
