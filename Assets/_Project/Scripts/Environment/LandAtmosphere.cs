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

        /// <summary>
        /// How much of the land's extra fog goes into the ground fog as well as the air: 1 all
        /// of it (as time of day and weather do), 0 none. Fog that hangs in the whole air keeps
        /// the wall beside the player clear while the corridor ahead fades out within metres.
        /// </summary>
        public float GroundFogShare;

        /// <summary>Multiplies the colour of the fog, the horizon and the ground below it.</summary>
        public Color FogTint;

        /// <summary>
        /// How much darker the fog is seen looking down at the ground than at the horizon, 0..1
        /// (fog lying over dark water and mud is lit less than the air above it). Keeps contrast
        /// in the first metres where a thick fog would otherwise wash the ground out.
        /// </summary>
        public float FogGroundShade;

        /// <summary>Multiplies the colour of the sun and the moon.</summary>
        public Color LightTint;

        /// <summary>Multiplies the intensity of the sun and the moon.</summary>
        public float LightIntensity;

        /// <summary>Which weather tends to follow in the land.</summary>
        public WeatherBias Weather;

        /// <summary>Multiplies the strength of the wind the weather brings (stronger in a dead, open forest).</summary>
        public float WindScale;

        /// <summary>
        /// Multiplies how wet the weather leaves the world (WorldWetness): below 1 a dry land
        /// darkens and glosses less in the rain and fills fewer puddles.
        /// </summary>
        public float WetnessScale;

        /// <summary>Share of the dry leaves that fall and blow around the camera (0 none, 1 all); faded in with the land.</summary>
        public float FallingLeaves;

        /// <summary>Share of the ash flakes that fall around the camera (0 none, 1 all); faded in with the land. Drawn by the same falling-leaves path with the ash atlas.</summary>
        public float FallingAsh;

        /// <summary>How dead and dry the moss on props looks (_LabyrinthDryness, 0 alive, 1 dry); faded in with the land.</summary>
        public float Dryness;

        /// <summary>
        /// How much the land lifts its sky, ambient light and fog in deep night, 0 none: 1
        /// doubles them at full darkness. A dry, open forest under a pale overcast keeps the
        /// shapes of the trees against the sky where the walls would go black.
        /// </summary>
        public float NightLift;

        /// <summary>Colour of that lift (alpha 0: neutral).</summary>
        public Color NightTint;

        private Color NightTintOrWhite => NightTint.a > 0f ? NightTint : Color.white;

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
                GroundFogShare = Mathf.Lerp(a.GroundFogShare, b.GroundFogShare, t),
                FogTint = Color.Lerp(a.FogTint, b.FogTint, t),
                FogGroundShade = Mathf.Lerp(a.FogGroundShade, b.FogGroundShade, t),
                LightTint = Color.Lerp(a.LightTint, b.LightTint, t),
                LightIntensity = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(a.LightIntensity, 0.01f)), Mathf.Log(Mathf.Max(b.LightIntensity, 0.01f)), t)),
                Weather = t < 0.5f ? a.Weather : b.Weather,
                WindScale = Mathf.Lerp(a.WindScale, b.WindScale, t),
                WetnessScale = Mathf.Lerp(a.WetnessScale, b.WetnessScale, t),
                FallingLeaves = Mathf.Lerp(a.FallingLeaves, b.FallingLeaves, t),
                FallingAsh = Mathf.Lerp(a.FallingAsh, b.FallingAsh, t),
                Dryness = Mathf.Lerp(a.Dryness, b.Dryness, t),
                NightLift = Mathf.Lerp(a.NightLift, b.NightLift, t),
                NightTint = Color.Lerp(a.NightTintOrWhite, b.NightTintOrWhite, t),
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

        /// <summary>
        /// The fog for the product <paramref name="ambient"/> of time of day, weather and drift
        /// and the preset gameplay asked for: <see cref="FogMultiplier"/> in the air, and in the
        /// ground fog only <see cref="GroundFogShare"/> of what the land adds (in the logarithm).
        /// </summary>
        public FogState Fog(float ambient, float preset)
        {
            float total = FogMultiplier(ambient, preset);
            float extra = Mathf.Max(total / Mathf.Max(ambient * preset, 1e-4f), 1e-3f);
            float ground = total / Mathf.Pow(extra, 1f - Mathf.Clamp01(GroundFogShare));
            return FogModel.Evaluate(total, ground);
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

            float night = Mathf.Clamp01(state.Darkness) * Mathf.Max(NightLift, 0f);
            if (night > 0f)
            {
                Color lift = Color.Lerp(Color.white, NightTintOrWhite, Mathf.Clamp01(state.Darkness)) * (1f + night);
                lift.a = 1f;
                state.SkyZenith *= lift;
                state.SkyHorizon *= lift;
                state.SkyUpper *= lift;
                state.SkyGround *= lift;
                state.FogColor *= lift;
                state.FogLightColor *= lift;
                state.LightIntensity *= 1f + night * 0.6f;
            }
        }
    }
}
