using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// What a land does to the sky, the light and the fog. <see cref="LandAtmospheres"/> holds
    /// one per <see cref="LandKind"/>; <see cref="LandFade"/> blends from one to the next when
    /// the player walks into another land.
    /// </summary>
    public struct LandAtmosphere
    {
        /// <summary>Multiplier of the fog density on top of time of day, weather and drift.</summary>
        public float FogScale;

        /// <summary>
        /// Exponent applied to the product of time of day, weather and drift before
        /// <see cref="FogScale"/>: 1 keeps their full swing, less flattens it, so a land with
        /// thick fog of its own does not also turn every foggy dawn into a wall.
        /// </summary>
        public float FogResponse;

        /// <summary>Multiplies the colour of the fog, the horizon and the ground below it.</summary>
        public Color FogTint;

        /// <summary>Multiplies the colour of the sun and the moon.</summary>
        public Color LightTint;

        /// <summary>Multiplies the intensity of the sun and the moon.</summary>
        public float LightIntensity;

        /// <summary>Which weather tends to follow in the land.</summary>
        public WeatherBias Weather;

        /// <summary>
        /// The blend of two lands, <paramref name="t"/> 0..1. Fog scale and light intensity are
        /// blended in the logarithm, so a fade takes as long to thin as to thicken. The weather
        /// bias is the one of whichever land weighs more.
        /// </summary>
        public static LandAtmosphere Lerp(in LandAtmosphere a, in LandAtmosphere b, float t)
        {
            t = Mathf.Clamp01(t);
            return new LandAtmosphere
            {
                FogScale = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(a.FogScale, 0.01f)), Mathf.Log(Mathf.Max(b.FogScale, 0.01f)), t)),
                FogResponse = Mathf.Lerp(a.FogResponse, b.FogResponse, t),
                FogTint = Color.Lerp(a.FogTint, b.FogTint, t),
                LightTint = Color.Lerp(a.LightTint, b.LightTint, t),
                LightIntensity = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(a.LightIntensity, 0.01f)), Mathf.Log(Mathf.Max(b.LightIntensity, 0.01f)), t)),
                Weather = t < 0.5f ? a.Weather : b.Weather,
            };
        }

        /// <summary>
        /// The fog density multiplier for the product <paramref name="ambient"/> of time of day,
        /// weather and drift, and the preset gameplay asked for (<see cref="FogModel.PresetScale"/>).
        /// A preset thinner than Normal is an explicit request for clear air and wins over the
        /// land: the land's own fog fades out with it. Normal and Thick stack on the land.
        /// </summary>
        public float FogMultiplier(float ambient, float preset)
        {
            ambient = Mathf.Max(ambient, 0.01f);
            preset = Mathf.Max(preset, 0.01f);
            float thin = FogModel.PresetScale(Atmosphere.FogPreset.Thin);
            float weight = Mathf.Clamp01(Mathf.Log(preset / thin) / Mathf.Log(1f / thin));
            float land = Mathf.Max(FogScale, 0.01f) * Mathf.Pow(ambient, FogResponse);
            return preset * Mathf.Exp(Mathf.Lerp(Mathf.Log(ambient), Mathf.Log(land), weight));
        }

        /// <summary>Applies the tints and the light of the land to the state of a time of day.</summary>
        public void ApplyTo(ref AtmosphereState state)
        {
            state.FogColor *= FogTint;
            state.FogLightColor *= FogTint;
            state.SkyHorizon *= FogTint;
            state.SkyGround *= FogTint;
            state.LightColor *= LightTint;
            state.LightIntensity *= LightIntensity;
        }
    }
}
