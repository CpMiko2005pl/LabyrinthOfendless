using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The atmosphere of every land, in one place. Nothing else in the environment asks which
    /// land it is in: it reads the blended values of <see cref="LandFade"/>.
    /// </summary>
    public static class LandAtmospheres
    {
        /// <summary>Overgrown Walls: the sky, light and weather as they always were.</summary>
        public static readonly LandAtmosphere Overgrown = new LandAtmosphere
        {
            FogScale = 1f,
            FogResponse = 1f,
            GroundFogShare = 1f,
            FogTint = Color.white,
            LightTint = Color.white,
            LightIntensity = 1f,
            Weather = WeatherBias.None,
        };

        /// <summary>
        /// Misty Marshes: one sees 15 to 25 m by day and less at night (DESIGN 3.5: "widać na
        /// kilkanaście metrów"), the fog and the light are cold grey-green, and the weather
        /// keeps coming back to fog and drizzle.
        /// </summary>
        public static readonly LandAtmosphere Marsh = new LandAtmosphere
        {
            FogScale = 8.4f,
            FogResponse = 0.45f,
            GroundFogShare = 0.35f,
            FogTint = new Color(0.86f, 0.95f, 0.88f, 1f),
            FogGroundShade = 0.45f,
            LightTint = new Color(0.92f, 1.0f, 0.94f, 1f),
            LightIntensity = 0.8f,
            //                    overcast clearing fog   drizzle rain  storm
            Weather = new WeatherBias(0.8f, 0.3f, 2.8f, 2.2f, 0.9f, 0.45f),
        };

        /// <summary>The atmosphere of a land.</summary>
        public static LandAtmosphere Of(LandKind land)
        {
            switch (land)
            {
                case LandKind.MistyMarshes:
                    return Marsh;
                // The Dead Forest has no look of its own yet (Package J, part 2): it stays overgrown.
                default:
                    return Overgrown;
            }
        }
    }
}
