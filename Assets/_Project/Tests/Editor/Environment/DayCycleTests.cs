using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Environment;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Environment
{
    /// <summary>The day as a function of time: sun, moon, light and the palette.</summary>
    public sealed class DayCycleTests
    {
        private const int Samples = 400;

        [Test]
        public void TheSunIsUpByDay_AndTheMoonByNight()
        {
            Assert.That(DayCycle.SunDirection(0.5f).y, Is.GreaterThan(0.6f), "noon");
            Assert.That(DayCycle.SunDirection(0f).y, Is.LessThan(-0.3f), "midnight");
            Assert.That(DayCycle.MoonDirection(0f).y, Is.GreaterThan(0.5f), "midnight");
            Assert.That(DayCycle.MoonDirection(0.5f).y, Is.LessThan(-0.3f), "noon");
            Assert.That(DayCycle.SunDirection(DayCycle.Sunrise).y, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(DayCycle.SunDirection(DayCycle.Sunset).y, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void TheNight_TakesAThirdOfTheDay()
        {
            int below = 0;
            for (int i = 0; i < Samples; i++)
            {
                if (DayCycle.SunDirection((i + 0.5f) / Samples).y < 0f)
                {
                    below++;
                }
            }

            Assert.That(below / (float)Samples, Is.EqualTo(1f / 3f).Within(0.01f));
        }

        [Test]
        public void TheGameStartsAtDawn_WithTheSunJustUp()
        {
            AtmosphereState dawn = DayCycle.Evaluate(Atmosphere.TimeOf(Atmosphere.TimePreset.Dawn));

            Assert.That(dawn.SunDirection.y, Is.InRange(0.02f, 0.3f));
            Assert.That(dawn.MoonIsLight, Is.False);
            Assert.That(dawn.LightIntensity, Is.GreaterThan(0f));
            Assert.That(dawn.FogScale, Is.GreaterThan(DayCycle.Evaluate(0.5f).FogScale), "dawn is foggier than noon");
        }

        [Test]
        public void DarknessRuns_FromZeroAtNoonToOneAtMidnight()
        {
            Assert.That(DayCycle.Evaluate(0.5f).Darkness, Is.EqualTo(0f));
            Assert.That(DayCycle.Evaluate(0f).Darkness, Is.EqualTo(1f));
            Assert.That(DayCycle.Evaluate(0.2f).Darkness, Is.InRange(0.1f, 0.5f));
            Assert.That(DayCycle.Evaluate(0.8f).Darkness, Is.InRange(0.1f, 0.5f));
        }

        [Test]
        public void TheNightSkyIsFarDarkerThanTheDay_ButNotBlack()
        {
            float day = DayCycle.Evaluate(0.5f).SkyHorizon.maxColorComponent;
            float night = DayCycle.Evaluate(0f).SkyHorizon.maxColorComponent;

            Assert.That(night, Is.LessThan(day * 0.15f));
            Assert.That(night, Is.GreaterThan(0.01f));
        }

        [Test]
        public void TheLight_NeverComesFromBelowAFewDegrees()
        {
            float min = Mathf.Sin(11.9f * Mathf.Deg2Rad);
            for (int i = 0; i < Samples; i++)
            {
                AtmosphereState state = DayCycle.Evaluate(i / (float)Samples);
                Assert.That(state.LightDirection.y, Is.GreaterThanOrEqualTo(min), "time " + state.Time);
                Assert.That(state.LightDirection.magnitude, Is.EqualTo(1f).Within(1e-3f));
            }
        }

        [Test]
        public void TheLightChangesBody_OnlyWhileItIsDark()
        {
            bool previous = DayCycle.Evaluate(0f).MoonIsLight;
            for (int i = 1; i <= Samples; i++)
            {
                AtmosphereState state = DayCycle.Evaluate(i / (float)Samples);
                if (state.MoonIsLight != previous)
                {
                    Assert.That(state.LightIntensity, Is.LessThan(0.02f), "the switch at time " + state.Time + " would be seen");
                }

                previous = state.MoonIsLight;
            }
        }

        [Test]
        public void TheDay_HasNoJumps()
        {
            AtmosphereState previous = DayCycle.Evaluate(0f);
            for (int i = 1; i <= Samples; i++)
            {
                AtmosphereState state = DayCycle.Evaluate(i / (float)Samples);
                Assert.That(Difference(state.SkyHorizon, previous.SkyHorizon), Is.LessThan(0.05f), "sky at time " + state.Time);
                Assert.That(Difference(state.FogColor, previous.FogColor), Is.LessThan(0.05f), "fog at time " + state.Time);
                Assert.That(Mathf.Abs(state.Exposure - previous.Exposure), Is.LessThan(0.1f), "exposure at time " + state.Time);
                Assert.That(Mathf.Abs(state.LightIntensity - previous.LightIntensity), Is.LessThan(0.05f), "light at time " + state.Time);
                Assert.That(Vector3.Angle(state.SunDirection, previous.SunDirection), Is.LessThan(3f), "sun at time " + state.Time);
                previous = state;
            }
        }

        [Test]
        public void NoHourTintsTheWorldWarm()
        {
            // Warm colour is reserved for fire: sky, fog and light never have more red than blue.
            for (int i = 0; i < Samples; i++)
            {
                AtmosphereState state = DayCycle.Evaluate(i / (float)Samples);
                Assert.That(state.SkyHorizon.r, Is.LessThanOrEqualTo(state.SkyHorizon.b), "sky at time " + state.Time);
                Assert.That(state.SkyZenith.r, Is.LessThanOrEqualTo(state.SkyZenith.b), "zenith at time " + state.Time);
                Assert.That(state.FogColor.r, Is.LessThanOrEqualTo(state.FogColor.b), "fog at time " + state.Time);
                Color fogTowardLight = state.FogColor + state.FogLightColor;
                Assert.That(fogTowardLight.r, Is.LessThanOrEqualTo(fogTowardLight.b * 1.03f), "fog toward the sun at time " + state.Time);
                Assert.That(state.LightColor.r - state.LightColor.b, Is.LessThan(0.06f), "light at time " + state.Time);
            }
        }

        [Test]
        public void TheSameTime_AlwaysLooksTheSame()
        {
            AtmosphereState a = DayCycle.Evaluate(0.37f);
            AtmosphereState b = DayCycle.Evaluate(1.37f);

            Assert.That(a.SkyHorizon, Is.EqualTo(b.SkyHorizon));
            Assert.That(Vector3.Distance(a.SunDirection, b.SunDirection), Is.LessThan(1e-4f));
        }

        private static float Difference(Color a, Color b)
        {
            return Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
        }
    }
}
