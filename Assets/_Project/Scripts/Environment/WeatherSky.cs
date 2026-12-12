using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// What the weather does to the sky, the light and the fog of a time of day. A heavier
    /// deck dims the day, swallows the sun's glow and the stars and lays the shadows flat;
    /// a thinning one opens gaps and lets the sun through. Applied to the state of
    /// <see cref="DayCycle.Evaluate"/> before anything is drawn or lit with it, so the sky,
    /// the ambient light and the reflections all agree.
    /// </summary>
    public static class WeatherSky
    {
        /// <summary>How much darker the cloud deck is under the heaviest sky.</summary>
        public const float StormSkyDimming = 0.42f;

        /// <summary>How much of the direct sun or moon light a storm sky takes away.</summary>
        public const float StormLightLoss = 0.7f;

        public static void Apply(ref AtmosphereState state, in WeatherLook look)
        {
            float heavy = Mathf.Clamp01(look.Heaviness);
            float clear = Mathf.Clamp01(-look.Heaviness);

            float sky = 1f - StormSkyDimming * heavy + 0.08f * clear;
            state.SkyZenith *= sky * (1f - 0.12f * heavy);
            state.SkyHorizon *= sky;
            state.SkyUpper *= sky;
            state.SkyGround *= sky;
            state.FogColor *= 1f - 0.33f * heavy + 0.05f * clear;
            state.FogLightColor *= 1f - 0.75f * heavy + 0.45f * clear;

            state.SunGlow *= 1f - 0.8f * heavy + 0.6f * clear;
            state.SunSide *= 1f - 0.6f * heavy + 0.8f * clear;
            state.MoonGlow *= 1f - 0.85f * heavy + 0.5f * clear;
            state.Stars *= 1f - heavy;

            // The deck closes under rain and opens a little as it clears, by day too.
            state.CloudGaps += 0.42f * clear - 0.35f * heavy;

            state.LightIntensity *= 1f - StormLightLoss * heavy + 0.45f * clear;

            // Under a storm sky the day is dim enough to matter (Atmosphere.Darkness), and the
            // eye opens up a little, so the image stays readable.
            state.Darkness = Mathf.Lerp(state.Darkness, 1f, 0.18f * heavy);
            state.Exposure += 0.35f * heavy;
        }
    }
}
