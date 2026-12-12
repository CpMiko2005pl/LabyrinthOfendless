using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Everything the sky, the light, the fog and the image grade need for one time of day,
    /// worked out by <see cref="DayCycle.Evaluate"/>. The same time always gives the same
    /// state. Colours are linear and may exceed 1.
    /// </summary>
    public struct AtmosphereState
    {
        /// <summary>Time of day, 0..1 (0 midnight, 0.5 noon).</summary>
        public float Time;

        /// <summary>Unit vector toward the sun. Points below the horizon at night.</summary>
        public Vector3 SunDirection;

        /// <summary>Unit vector toward the moon. Points below the horizon by day.</summary>
        public Vector3 MoonDirection;

        /// <summary>True when the directional light stands for the moon.</summary>
        public bool MoonIsLight;

        /// <summary>
        /// Unit vector toward the body the directional light stands for, never lower than a
        /// few degrees above the horizon so shadows stay finite.
        /// </summary>
        public Vector3 LightDirection;

        /// <summary>Colour of the directional light (sRGB, as Light.color expects).</summary>
        public Color LightColor;

        /// <summary>Intensity of the directional light.</summary>
        public float LightIntensity;

        public Color SkyZenith;
        public Color SkyHorizon;
        public Color SkyUpper;
        public Color SkyGround;

        /// <summary>Glow of the sun behind the clouds.</summary>
        public Color SunGlow;

        /// <summary>How much the whole sky brightens on the sun's side, 0..1.</summary>
        public float SunSide;

        /// <summary>Glow of the moon behind the clouds.</summary>
        public Color MoonGlow;

        /// <summary>Brightness of the moon's disc, as a multiple of its glow.</summary>
        public float MoonDisc;

        /// <summary>Share of the sky left open between the clouds, 0..1.</summary>
        public float CloudGaps;

        /// <summary>Visibility of the stars, 0..1.</summary>
        public float Stars;

        /// <summary>Colour of the fog looking away from the light.</summary>
        public Color FogColor;

        /// <summary>Added to the fog colour looking toward the light.</summary>
        public Color FogLightColor;

        /// <summary>
        /// Unit vector toward whichever of sun and moon glows brighter. The fog brightens
        /// toward it, even while that body is still just below the horizon.
        /// </summary>
        public Vector3 FogLightDirection;

        /// <summary>Multiplier of the fog density for this time of day.</summary>
        public float FogScale;

        /// <summary>Brightness of the Beacon.</summary>
        public float Beacon;

        /// <summary>0 by day, 1 in deep night.</summary>
        public float Darkness;

        /// <summary>Exposure of the final image, in stops.</summary>
        public float Exposure;
    }
}
