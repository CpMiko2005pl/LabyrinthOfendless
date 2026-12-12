using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The weather of the labyrinth as numbers: what each kind of weather looks like, how
    /// long it lasts, which one tends to follow which, and how fast the stone soaks up the
    /// rain and dries again. Pure functions, so the tests can pin them down.
    /// </summary>
    public static class WeatherModel
    {
        /// <summary>Wetness the world starts with (same as <c>WorldWetness.DefaultValue</c>).</summary>
        public const float StartWetness = 0.55f;

        private const int PresetCount = 6;

        // How long the stone takes to soak through under a downpour and under drizzle, and how
        // long it takes to dry back toward the weather's dry level, in seconds (time to 63 %).
        private const float SoakSecondsHeavy = 45f;
        private const float SoakSecondsLight = 240f;
        private const float DrySeconds = 420f;

        //                           rain   storm  fog    heavy  wind   gusts  dry
        private static readonly WeatherLook s_overcast = Look(0.00f, 0.00f, 1.00f, 0.00f, 0.45f, 0.75f, 0.45f);
        private static readonly WeatherLook s_clearing = Look(0.00f, 0.00f, 0.60f, -1.0f, 0.35f, 0.60f, 0.25f);
        private static readonly WeatherLook s_fog = Look(0.00f, 0.00f, 2.40f, 0.10f, 0.15f, 0.40f, 0.60f);
        private static readonly WeatherLook s_drizzle = Look(0.30f, 0.00f, 1.35f, 0.35f, 0.40f, 0.60f, 0.65f);
        private static readonly WeatherLook s_rain = Look(0.70f, 0.08f, 1.45f, 0.65f, 0.60f, 0.80f, 0.80f);
        private static readonly WeatherLook s_storm = Look(1.00f, 1.00f, 1.30f, 1.00f, 0.92f, 1.00f, 0.90f);

        // Which weather tends to follow which (rows: from, columns: to, in the order of
        // Atmosphere.WeatherPreset). Rain builds up and dies down through the lighter kinds,
        // so a storm seldom comes out of nowhere.
        private static readonly float[,] s_next =
        {
            //  overcast clearing fog   drizzle rain  storm
            { 0.00f, 0.22f, 0.20f, 0.33f, 0.15f, 0.10f }, // overcast
            { 0.60f, 0.00f, 0.15f, 0.25f, 0.00f, 0.00f }, // clearing
            { 0.50f, 0.15f, 0.00f, 0.35f, 0.00f, 0.00f }, // fog
            { 0.35f, 0.00f, 0.15f, 0.00f, 0.40f, 0.10f }, // drizzle
            { 0.35f, 0.00f, 0.00f, 0.35f, 0.00f, 0.30f }, // rain
            { 0.15f, 0.00f, 0.00f, 0.25f, 0.60f, 0.00f }, // storm
        };

        /// <summary>The look of a kind of weather.</summary>
        public static WeatherLook LookOf(Atmosphere.WeatherPreset preset)
        {
            switch (preset)
            {
                case Atmosphere.WeatherPreset.Clearing: return s_clearing;
                case Atmosphere.WeatherPreset.Fog: return s_fog;
                case Atmosphere.WeatherPreset.Drizzle: return s_drizzle;
                case Atmosphere.WeatherPreset.Rain: return s_rain;
                case Atmosphere.WeatherPreset.Storm: return s_storm;
                default: return s_overcast;
            }
        }

        /// <summary>
        /// How long a kind of weather holds once it has arrived, in seconds, for a roll in 0..1:
        /// a few minutes, the usual overcast longer, storms shorter.
        /// </summary>
        public static float HoldSeconds(Atmosphere.WeatherPreset preset, float roll)
        {
            roll = Mathf.Clamp01(roll);
            switch (preset)
            {
                case Atmosphere.WeatherPreset.Overcast: return Mathf.Lerp(200f, 380f, roll);
                case Atmosphere.WeatherPreset.Storm: return Mathf.Lerp(110f, 200f, roll);
                default: return Mathf.Lerp(140f, 260f, roll);
            }
        }

        /// <summary>
        /// Seconds the change from one weather to another takes. Rain arrives over about a
        /// minute; the step into a storm and the clearing after it take a little longer.
        /// </summary>
        public static float BlendSeconds(Atmosphere.WeatherPreset from, Atmosphere.WeatherPreset to)
        {
            if (from == Atmosphere.WeatherPreset.Storm || to == Atmosphere.WeatherPreset.Storm)
            {
                return 80f;
            }

            if (to == Atmosphere.WeatherPreset.Fog || from == Atmosphere.WeatherPreset.Fog)
            {
                return 70f;
            }

            return 55f;
        }

        /// <summary>The weather that follows <paramref name="current"/> for a roll in 0..1. Never the same one.</summary>
        public static Atmosphere.WeatherPreset Next(Atmosphere.WeatherPreset current, float roll)
        {
            return Next(current, roll, WeatherBias.None);
        }

        /// <summary>
        /// The weather that follows <paramref name="current"/> for a roll in 0..1 in a land whose
        /// <paramref name="bias"/> makes some kinds more or less likely. Never the same one.
        /// </summary>
        public static Atmosphere.WeatherPreset Next(Atmosphere.WeatherPreset current, float roll, in WeatherBias bias)
        {
            int from = Mathf.Clamp((int)current, 0, PresetCount - 1);
            float total = 0f;
            for (int to = 0; to < PresetCount; to++)
            {
                total += s_next[from, to] * bias.Of((Atmosphere.WeatherPreset)to);
            }

            float pick = Mathf.Clamp01(roll) * total;
            int last = 0;
            for (int to = 0; to < PresetCount; to++)
            {
                float weight = s_next[from, to] * bias.Of((Atmosphere.WeatherPreset)to);
                if (weight <= 0f)
                {
                    continue;
                }

                last = to;
                if (pick < weight)
                {
                    return (Atmosphere.WeatherPreset)to;
                }

                pick -= weight;
            }

            return (Atmosphere.WeatherPreset)last;
        }

        /// <summary>
        /// The wetness of the world after <paramref name="deltaTime"/> seconds. Rain soaks the
        /// stone and fills the puddles, quickly in a downpour and slowly in drizzle; without
        /// rain it dries toward the weather's dry level over several minutes.
        /// </summary>
        public static float StepWetness(float wetness, float rain, float dryWetness, float deltaTime)
        {
            wetness = Mathf.Clamp01(wetness);
            rain = Mathf.Clamp01(rain);
            if (deltaTime <= 0f)
            {
                return wetness;
            }

            float rainTarget = rain > 0.01f ? SoakedWetness(rain) : 0f;
            float target = Mathf.Max(rainTarget, dryWetness);
            float seconds;
            if (target >= wetness)
            {
                seconds = rain > 0.01f ? Mathf.Lerp(SoakSecondsLight, SoakSecondsHeavy, rain) : DrySeconds;
            }
            else
            {
                seconds = DrySeconds;
            }

            float step = 1f - Mathf.Exp(-deltaTime / seconds);
            return Mathf.Clamp01(wetness + (target - wetness) * step);
        }

        /// <summary>
        /// How wet a steady rain of <paramref name="rain"/> (0..1) leaves the world in the end:
        /// a downpour fills the puddles, drizzle stops short of them.
        /// </summary>
        public static float SoakedWetness(float rain)
        {
            return Mathf.Lerp(0.72f, 1f, Mathf.Clamp01((Mathf.Clamp01(rain) - 0.2f) / 0.6f));
        }

        private static WeatherLook Look(float rain, float storm, float fog, float heaviness, float wind, float gustiness, float dryWetness)
        {
            return new WeatherLook
            {
                Rain = rain,
                Storm = storm,
                Fog = fog,
                Heaviness = heaviness,
                Wind = wind,
                Gustiness = gustiness,
                DryWetness = dryWetness,
            };
        }
    }
}
