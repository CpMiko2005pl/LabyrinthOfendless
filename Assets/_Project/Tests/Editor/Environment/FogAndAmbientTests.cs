using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Environment;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Tests.Editor.Environment
{
    /// <summary>Fog density, visibility range and the ambient probe taken from the sky.</summary>
    public sealed class FogAndAmbientTests
    {
        [Test]
        public void ThickerFog_ShortensTheVisibility()
        {
            float thin = FogModel.Evaluate(FogModel.PresetScale(Atmosphere.FogPreset.Thin)).Visibility;
            float normal = FogModel.Evaluate(FogModel.PresetScale(Atmosphere.FogPreset.Normal)).Visibility;
            float thick = FogModel.Evaluate(FogModel.PresetScale(Atmosphere.FogPreset.Thick)).Visibility;

            Assert.That(thin, Is.GreaterThan(normal));
            Assert.That(normal, Is.GreaterThan(thick));
            Assert.That(thick, Is.InRange(20f, 80f), "thick fog really changes the game");
            Assert.That(normal, Is.InRange(80f, 200f));
        }

        [Test]
        public void AtTheVisibilityRange_FivePercentOfTheContrastIsLeft()
        {
            FogState fog = FogModel.Evaluate(1.4f);
            float distance = fog.Visibility;

            // The same formula as LabyrinthFogAmount for a level ray at eye height (1.7 m).
            float depth = Mathf.Pow(fog.DistanceDensity * distance, 2f)
                + fog.HeightDensity * Mathf.Exp(-1.7f * fog.HeightFalloff) * distance;

            Assert.That(Mathf.Exp(-depth), Is.EqualTo(0.05f).Within(0.002f));
        }

        [Test]
        public void TheDrift_StaysWithinItsRange_AndMovesOverMinutes()
        {
            float min = float.MaxValue;
            float max = float.MinValue;
            for (int second = 0; second < 3600; second += 5)
            {
                float drift = FogModel.Drift(second);
                min = Mathf.Min(min, drift);
                max = Mathf.Max(max, drift);
                Assert.That(Mathf.Abs(FogModel.Drift(second + 1f) - drift), Is.LessThan(0.02f), "no sudden change in one second");
            }

            Assert.That(min, Is.InRange(0.6f, 0.95f));
            Assert.That(max, Is.InRange(1.1f, 1.65f));
        }

        [Test]
        public void AnEvenSky_LightsEverySideAlike_WithItsOwnBrightness()
        {
            var color = new Color(0.4f, 0.5f, 0.6f);
            var state = new AtmosphereState
            {
                SkyHorizon = color / SkyMean,
                SkyZenith = color / SkyMean,
                FogColor = color,
                SkyGround = color,
                SunDirection = Vector3.up,
                MoonDirection = Vector3.down,
            };

            SphericalHarmonicsL2 probe = SkyAmbient.Compute(state);
            Vector3[] directions = { Vector3.up, Vector3.down, Vector3.right, new Vector3(0.6f, 0.64f, -0.48f) };
            var results = new Color[directions.Length];
            probe.Evaluate(directions, results);

            Color expected = SkyAmbient.Neutral(color) * SkyAmbient.Strength;
            foreach (Color result in results)
            {
                Assert.That(result.r, Is.EqualTo(expected.r).Within(0.03f));
                Assert.That(result.g, Is.EqualTo(expected.g).Within(0.03f));
                Assert.That(result.b, Is.EqualTo(expected.b).Within(0.03f));
            }
        }

        [Test]
        public void TheAmbientLight_IsCloserToWhiteThanTheSky()
        {
            var sky = new Color(0.5f, 0.7f, 1f);
            Color ambient = SkyAmbient.Neutral(sky);

            Assert.That(ambient.b - ambient.r, Is.LessThan((sky.b - sky.r) * 0.5f));
            Assert.That(ambient.b, Is.GreaterThanOrEqualTo(ambient.r), "still never warm");
            float before = 0.2126f * sky.r + 0.7152f * sky.g + 0.0722f * sky.b;
            float after = 0.2126f * ambient.r + 0.7152f * ambient.g + 0.0722f * ambient.b;
            Assert.That(after, Is.EqualTo(before).Within(1e-4f), "same brightness");
        }

        [Test]
        public void ByDay_LightComesFromAbove_AndMoreFromTheSunSide()
        {
            AtmosphereState dawn = DayCycle.Evaluate(Atmosphere.TimeOf(Atmosphere.TimePreset.Dawn));
            SphericalHarmonicsL2 probe = SkyAmbient.Compute(dawn);

            var towardSun = new Vector3(dawn.SunDirection.x, 0f, dawn.SunDirection.z).normalized;
            Vector3[] directions = { Vector3.up, Vector3.down, towardSun, -towardSun };
            var results = new Color[directions.Length];
            probe.Evaluate(directions, results);

            Assert.That(results[0].g, Is.GreaterThan(results[1].g * 2f), "the sky is brighter than the ground");
            Assert.That(results[2].g, Is.GreaterThan(results[3].g), "a wall facing the sunrise is lighter");
        }

        private const float SkyMean = (SkyAmbient.ThinCloud + SkyAmbient.ThickCloud) * 0.5f;
    }
}
