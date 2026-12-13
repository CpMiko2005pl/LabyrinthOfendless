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
        public void BladeMuryFadeOutAllOutdoorLayersAndAllowReversingAtTheBorder()
        {
            Vector3 quiet = LandAmbience.WeightsFor(LandKind.BladeMury);
            Assert.That(quiet, Is.EqualTo(Vector3.zero));
            foreach (LandKind land in new[] { LandKind.OvergrownWalls, LandKind.MistyMarshes, LandKind.DeadForest })
            {
                Vector3 outside = LandAmbience.WeightsFor(land);
                Vector3 midway = LandAmbience.BlendWeights(outside, quiet, 0.5f);
                Assert.That(midway, Is.EqualTo(outside * 0.5f));
                Assert.That(LandAmbience.BlendWeights(midway, outside, 0f), Is.EqualTo(midway));
                Assert.That(LandAmbience.BlendWeights(midway, outside, 1f), Is.EqualTo(outside));
            }
        }

        [Test]
        public void GlebiaMutesOutdoorLayersAndTheStillAirOfBladeMury()
        {
            Assert.That(LandAmbience.WeightsFor(LandKind.Glebia), Is.EqualTo(Vector3.zero));
            Assert.That(LandAmbience.StillAirWeightFor(LandKind.Glebia), Is.Zero);
            Assert.That(LandAmbience.StillAirWeightFor(LandKind.BladeMury), Is.EqualTo(1f));
        }

        [Test]
        public void BladeMuryUseQuietAirInsteadOfGusts()
        {
            var air = Resources.Load<StillAir>("Audio/StillAir");
            Assert.That(air, Is.Not.Null);
            Assert.That(air.Loop, Is.Not.Null);
            Assert.That(air.Loop.name, Is.EqualTo("wind_calm_loop_01"));
            Assert.That(air.Volume, Is.GreaterThan(0f).And.LessThan(AudioBootstrap.LoadConfig().WindCorridorVolume));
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
