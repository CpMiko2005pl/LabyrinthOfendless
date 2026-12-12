using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>Checks the wind the foliage and the audio read.</summary>
    public sealed class WorldWindTests
    {
        [SetUp]
        [TearDown]
        public void ResetWind()
        {
            WorldWind.ResetToDefault();
        }

        [Test]
        public void Gusts_StayInRangeAndVaryOverTheRegion()
        {
            float lowest = 1f;
            float highest = 0f;
            for (int i = 0; i < 400; i++)
            {
                float gust = WorldWind.SampleGust(new Vector3(i * 3.7f % 386f, 0f, i * 11.3f % 386f));
                Assert.That(gust, Is.InRange(0f, 1f));
                lowest = Mathf.Min(lowest, gust);
                highest = Mathf.Max(highest, gust);
            }

            Assert.That(lowest, Is.LessThan(0.15f), "there are lulls");
            Assert.That(highest, Is.GreaterThan(0.85f), "there are gusts");
        }

        [Test]
        public void Strength_FollowsTheSettings()
        {
            var position = new Vector3(120f, 0f, 45f);

            WorldWind.Strength = 0f;
            Assert.That(WorldWind.SampleStrength(position), Is.Zero);

            WorldWind.Strength = 0.6f;
            WorldWind.Gustiness = 0f;
            Assert.That(WorldWind.SampleStrength(position), Is.EqualTo(0.6f).Within(0.0001f), "an even wind is its strength everywhere");

            WorldWind.Gustiness = 1f;
            Assert.That(WorldWind.SampleStrength(position), Is.InRange(0.6f * 0.25f - 0.0001f, 0.6f * 1.75f + 0.0001f));

            WorldWind.Strength = 3f;
            Assert.That(WorldWind.Strength, Is.EqualTo(1f), "strength is clamped");
        }

        [Test]
        public void Advance_CarriesTheGustsDownwindAndSetsTheGlobals()
        {
            WorldWind.Direction = new Vector3(1f, 5f, 0f);
            Assert.That(WorldWind.Direction, Is.EqualTo(Vector3.right), "the wind is level");

            var position = new Vector3(50f, 0f, 80f);
            float before = WorldWind.SampleGust(position);
            Vector4 phaseBefore = Shader.GetGlobalVector(WorldWind.PhasePropertyName);

            const float Seconds = 2f;
            WorldWind.Advance(Seconds);

            // The gust that was here is now further downwind.
            Vector3 downwind = position + WorldWind.Direction * (WorldWind.GustSpeed * Seconds);
            Assert.That(WorldWind.SampleGust(downwind), Is.EqualTo(before).Within(0.001f));

            Vector4 wind = Shader.GetGlobalVector(WorldWind.WindPropertyName);
            Vector4 phase = Shader.GetGlobalVector(WorldWind.PhasePropertyName);
            Assert.That(wind.x, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(wind.w, Is.EqualTo(WorldWind.Strength).Within(0.0001f));
            Assert.That(phase.x - phaseBefore.x, Is.EqualTo(WorldWind.GustSpeed * Seconds).Within(0.01f));
            Assert.That(phase.y, Is.GreaterThan(phaseBefore.y));
            Assert.That(phase.z, Is.GreaterThan(phaseBefore.z));
            Assert.That(phase.w, Is.EqualTo(WorldWind.Gustiness).Within(0.0001f));
        }
    }
}
