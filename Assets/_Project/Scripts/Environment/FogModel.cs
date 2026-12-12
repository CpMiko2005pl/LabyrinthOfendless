using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// How thick the fog is: a base density, scaled by the time of day, by the preset the
    /// weather asks for and by a slow drift that makes banks roll in and thin out over a few
    /// minutes. Also answers how far one can see through it.
    /// </summary>
    public static class FogModel
    {
        /// <summary>Distance fog at scale 1: things fade out around 140 m.</summary>
        public const float BaseDistanceDensity = 0.0125f;

        /// <summary>Height fog at ground level at scale 1.</summary>
        public const float BaseHeightDensity = 0.018f;

        /// <summary>The height fog falls to 37 % this far above the ground, in metres.</summary>
        public const float HeightScale = 1.8f;

        /// <summary>Thickness of the fog layer that rays to the sky cross, in metres.</summary>
        public const float SkyLayer = 24f;

        /// <summary>Seconds over which the drift wanders from thin to thick and back, roughly.</summary>
        public const float DriftPeriod = 170f;

        /// <summary>Strength of the noise that breaks the height fog into banks, 0..1.</summary>
        public const float BankStrength = 0.55f;

        /// <summary>Size of one tile of that noise, in metres.</summary>
        public const float BankTileSize = 160f;

        /// <summary>Speed of the wind that carries the banks, metres per second (x, z).</summary>
        public static readonly Vector2 Wind = new Vector2(0.9f, 0.4f);

        private const float EyeHeight = 1.7f;

        // A figure is lost when less than this share of its contrast is left.
        private const float VisibleContrast = 0.05f;
        private const float MinVisibility = 4f;

        /// <summary>The density multiplier a preset stands for.</summary>
        public static float PresetScale(Atmosphere.FogPreset preset)
        {
            switch (preset)
            {
                case Atmosphere.FogPreset.Thin: return 0.45f;
                case Atmosphere.FogPreset.Thick: return 2.3f;
                default: return 1f;
            }
        }

        /// <summary>The slow drift of the density at a moment of game time: between about 0.65 and 1.6.</summary>
        public static float Drift(float elapsedSeconds)
        {
            float noise = Mathf.PerlinNoise(elapsedSeconds / DriftPeriod + 11.3f, 0.37f);
            return Mathf.Exp(Mathf.Lerp(-0.43f, 0.47f, Mathf.Clamp01(noise)));
        }

        /// <summary>The fog for a density multiplier (time of day x preset x drift).</summary>
        public static FogState Evaluate(float scale)
        {
            return Evaluate(scale, scale);
        }

        /// <summary>
        /// The fog for a density multiplier of the air and another of the ground fog; a land
        /// whose fog fills the whole air rather than lying on the ground thickens the first
        /// more than the second.
        /// </summary>
        public static FogState Evaluate(float scale, float groundScale)
        {
            scale = Mathf.Max(scale, 0.01f);
            groundScale = Mathf.Max(groundScale, 0.01f);
            var fog = new FogState
            {
                DistanceDensity = BaseDistanceDensity * scale,
                // The ground fog answers more strongly than the air above it.
                HeightDensity = BaseHeightDensity * Mathf.Pow(groundScale, 1.6f),
                HeightFalloff = 1f / HeightScale,
                SkyLayer = SkyLayer,
            };
            fog.Visibility = VisibilityRange(fog);
            return fog;
        }

        /// <summary>
        /// The distance at which a level ray from eye height has lost all but 5 % of its
        /// contrast: the positive root of (a d)^2 + b d = ln(1 / 0.05).
        /// </summary>
        public static float VisibilityRange(in FogState fog)
        {
            float a = fog.DistanceDensity * fog.DistanceDensity;
            float b = fog.HeightDensity * Mathf.Exp(-EyeHeight * fog.HeightFalloff);
            float depth = -Mathf.Log(VisibleContrast);
            float range = a > 1e-10f
                ? (-b + Mathf.Sqrt(b * b + 4f * a * depth)) / (2f * a)
                : (b > 1e-6f ? depth / b : Atmosphere.ClearVisibilityRange);
            return Mathf.Clamp(range, MinVisibility, Atmosphere.ClearVisibilityRange);
        }
    }
}
