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
            WindScale = 1f,
            WetnessScale = 1f,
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
            WindScale = 1f,
            WetnessScale = 1f,
        };

        /// <summary>
        /// Dead Forest: dry and clearer than the marsh but dim and amber-grey; one sees 60 to 90 m
        /// by day. The wind is stronger, the weather mostly overcast and clearing, rain is rare,
        /// and what rain falls leaves the stone and litter less wet.
        /// </summary>
        public static readonly LandAtmosphere DeadForest = new LandAtmosphere
        {
            FogScale = 2.2f,
            FogResponse = 0.8f,
            GroundFogShare = 0.6f,
            FogTint = new Color(1.0f, 0.97f, 0.92f, 1f),
            FogGroundShade = 0.12f,
            LightTint = new Color(1.0f, 0.95f, 0.88f, 1f),
            LightIntensity = 0.82f,
            //                    overcast clearing fog   drizzle rain  storm
            Weather = new WeatherBias(2.0f, 1.7f, 0.55f, 0.45f, 0.3f, 0.35f),
            WindScale = 1.55f,
            WetnessScale = 0.45f,
            FallingLeaves = 1f,
            Dryness = 1f,

            // Night: a dim, cold overcast over the bare crowns, darker than the base night so a
            // wall in the torch's beam stays well above the sky, yet still lighter than the
            // trunks and walls, which stand black against it.
            NightLift = 0.15f,
            NightTint = new Color(0.6f, 0.66f, 0.78f, 1f),
        };

        public static readonly LandAtmosphere HunterQuarter = new LandAtmosphere
        {
            FogScale = 3.1f,
            FogResponse = .64f,
            GroundFogShare = .22f,
            FogTint = new Color(.96f, .93f, .9f),
            FogGroundShade = .18f,
            LightTint = new Color(.97f, .97f, .96f),
            LightIntensity = .83f,
            Weather = new WeatherBias(2.6f, .6f, .8f, .24f, .19f, .2f),
            WindScale = .78f,
            WetnessScale = .23f,
            Dryness = 1f,
            NightLift = .17f,
            NightTint = new Color(1f, .65f, .43f),
        };

        /// <summary>
        /// Popielisko (docs/krainy/popielisko.md §3): a grey suspension of ash in the air, one
        /// sees 35 to 60 m by day; at night the embers are the only warm accent. No leaves fall;
        /// ash does (<see cref="LandAtmosphere.FallingAsh"/>).
        /// </summary>
        public static readonly LandAtmosphere Popielisko = new LandAtmosphere
        {
            FogScale = 3.4f,
            FogResponse = 0.70f,
            GroundFogShare = 0.50f,
            FogTint = new Color(0.82f, 0.80f, 0.77f, 1f),
            FogGroundShade = 0.25f,
            LightTint = new Color(0.98f, 0.94f, 0.88f, 1f),
            LightIntensity = 0.78f,
            //                    overcast clearing fog   drizzle rain  storm
            Weather = new WeatherBias(2.4f, 0.7f, 1.6f, 0.25f, 0.18f, 0.22f),
            WindScale = 0.85f,
            WetnessScale = 0.30f,
            FallingLeaves = 0f,
            FallingAsh = 1f,
            Dryness = 1f,
            NightLift = 0.08f,
            NightTint = new Color(0.55f, 0.52f, 0.50f, 1f),
        };

        /// <summary>
        /// Blade Mury (docs/krainy/blade_mury.md §3): almost white fog, one sees 35 to 60 m
        /// by day and then only whiteness; flat overcast light, nearly no wind, and a pale
        /// night in which the walls stay lighter than the ground. Nothing falls.
        /// </summary>
        public static readonly LandAtmosphere BladeMury = new LandAtmosphere
        {
            FogScale = 3.4f,
            FogResponse = 0.7f,
            GroundFogShare = 0.45f,
            FogTint = new Color(0.97f, 0.97f, 0.96f, 1f),
            FogGroundShade = 0.08f,
            // Second look (muse27): the flat 0.78 under a cool tint left the day
            // as grey as the other lands; a brighter, warm-neutral overcast makes
            // the bleached stone read palest at first glance without blue ice.
            LightTint = new Color(1.00f, 0.98f, 0.94f, 1f),
            LightIntensity = 1.02f,
            //                    overcast clearing fog   drizzle rain  storm
            Weather = new WeatherBias(3.0f, 0.7f, 1.2f, 0.15f, 0.08f, 0.05f),
            WindScale = 0.12f,
            WetnessScale = 0.25f,
            FallingLeaves = 0f,
            FallingAsh = 0f,
            Dryness = 0.7f,
            NightLift = 0.22f,
            NightTint = new Color(0.60f, 0.63f, 0.68f, 1f),
        };

        /// <summary>
        /// Głębia (docs/krainy/glebia.md §2): cold blue fog, one sees 25 to 40 m by day;
        /// an alien, dim light; the air almost stands still and the stone is always wet.
        /// The night stays dark: only the veins glow.
        /// </summary>
        public static readonly LandAtmosphere Glebia = new LandAtmosphere
        {
            FogScale = 3.4f,
            FogResponse = 0.70f,
            GroundFogShare = 0.50f,
            FogTint = new Color(0.90f, 0.93f, 0.97f, 1f),
            FogGroundShade = 0.35f,
            // Second look (muse26): the old (0.82, 0.88, 1.00) over the old blue
            // stone tint saturated the whole day frame blue; the light stays cold
            // and wrong, but almost neutral, so the wet black stone reads as stone.
            LightTint = new Color(0.90f, 0.94f, 1.00f, 1f),
            // The sheet's 0.72 left the day as dark as the night against the black
            // stone (muse13, day screenshot); 0.95 still read as night in a corridor
            // (gpt2's fourth trial): lifted with a paler fog so the day reads as a
            // day frame (mean luminance in the other lands' day range), still dim
            // and wrong under the fixed sky (muse21). Round 1 (1.35) lifted the
            // wall crop only from 36.7 to 42.5 mean luminance and the full frame
            // stayed near 33 (black alien sky above the wall), so round 2 lifts
            // the light and the fog tint again.
            LightIntensity = 2.0f,
            //                    overcast clearing fog   drizzle rain  storm
            Weather = new WeatherBias(2.2f, 0.5f, 1.6f, 0.4f, 0.25f, 0.9f),
            WindScale = 0.60f,
            WetnessScale = 1.20f,
            FallingLeaves = 0f,
            FallingAsh = 0f,
            Dryness = 0f,
            NightLift = 0.05f,
            NightTint = new Color(0.45f, 0.75f, 0.85f, 1f),
        };

        /// <summary>The atmosphere of a land.</summary>
        public static LandAtmosphere Of(LandKind land)
        {
            switch (land)
            {
                case LandKind.MistyMarshes:
                    return Marsh;
                case LandKind.HunterQuarter:
                    return HunterQuarter;
                case LandKind.Popielisko:
                    return Popielisko;
                case LandKind.BladeMury:
                    return BladeMury;
                case LandKind.Glebia:
                    return Glebia;
                case LandKind.DeadForest:
                    return DeadForest;
                default:
                    return Overgrown;
            }
        }
    }
}
