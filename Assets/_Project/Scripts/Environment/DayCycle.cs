using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The day of the labyrinth: where the sun and the moon stand and what the sky, the light
    /// and the fog look like at every time of day. A pure function of the time, so a given
    /// time always looks the same. The look is tuned in the key list below.
    /// </summary>
    public static class DayCycle
    {
        /// <summary>Length of a full day in seconds: 20 minutes of daylight, 10 of night.</summary>
        public const float DefaultDayLengthSeconds = 1800f;

        /// <summary>The sun crosses the horizon at these times.</summary>
        public const float Sunrise = 1f / 6f;
        public const float Sunset = 5f / 6f;

        // The Beacon stands to the north (+Z). The sun rises in the east-north-east, peaks in
        // the south-south-east and sets in the west-south-west, so it never shines straight
        // down a corridor: the corridors run north-south and east-west.
        private const float SunRiseAzimuth = 65f;
        private const float SunPeakElevation = 52f;
        private const float MoonRiseAzimuth = 118f;
        private const float MoonPeakElevation = 44f;

        // The directional light never drops below this, or the shadows of the walls would
        // stretch without end.
        private const float MinLightElevation = 12f;

        private const float MoonLightIntensity = 0.13f;
        private const float MoonGlowBrightness = 0.13f;
        private const float MoonDiscBrightness = 9f;

        // The fog is a little darker than the cloud deck near the horizon: a grey band under
        // the sky, into which far walls sink.
        private const float FogBrightness = 0.78f;

        // Only the night keeps a faint cold cast of the moon.
        private static readonly Color s_nightTint = new Color(0.640f, 0.672f, 0.755f);
        private static readonly Color s_twilightTint = new Color(0.683f, 0.710f, 0.765f);

        // The sky and the fog are a plain overcast grey by day, a hair cooler than neutral so
        // nothing reads warm, and no blue at any hour. Warm colour belongs to fire:
        // the low sun only gets a pale, barely warm white, and only in the glow around it;
        // the light on the stone stays neutral.
        private static readonly Color s_sunGlowColor = new Color(1.00f, 0.95f, 0.89f);
        private static readonly Color s_sunLightColor = new Color(1.00f, 0.985f, 0.96f);
        private static readonly Color s_moonColor = new Color(0.78f, 0.86f, 1.00f);
        private static readonly Color s_moonLightColor = new Color(0.80f, 0.88f, 1.00f);
        private static readonly Color s_groundTint = new Color(0.85f, 0.95f, 0.85f);

        //                       time    tint                                 bright  sun    glow   moon  dark   stars  fog    beacon exposure
        private static readonly DayKey[] s_keys =
        {
            new DayKey(0.000f, s_nightTint,                        0.060f, 0.00f, 0.00f, 1f, 1.00f, 1.00f, 1.00f, 0.34f, 1.5f), // midnight
            new DayKey(0.120f, s_nightTint,                        0.060f, 0.00f, 0.00f, 1f, 1.00f, 1.00f, 1.15f, 0.34f, 1.5f),
            new DayKey(0.150f, s_twilightTint,                     0.120f, 0.00f, 0.25f, 0f, 0.80f, 0.35f, 1.20f, 0.60f, 1.0f), // first light
            new DayKey(0.172f, new Color(0.772f, 0.787f, 0.803f),  0.410f, 0.00f, 0.50f, 0f, 0.50f, 0.00f, 1.30f, 1.30f, 0.35f), // sunrise
            new DayKey(0.200f, new Color(0.822f, 0.838f, 0.855f),  0.780f, 0.38f, 0.60f, 0f, 0.28f, 0.00f, 1.30f, 1.90f, 0f), // dawn: the game starts here
            new DayKey(0.270f, new Color(0.834f, 0.850f, 0.867f),  0.970f, 0.40f, 0.50f, 0f, 0.05f, 0.00f, 0.90f, 2.30f, -0.3f),
            new DayKey(0.500f, new Color(0.845f, 0.862f, 0.879f),  1.100f, 0.38f, 0.45f, 0f, 0.00f, 0.00f, 0.60f, 2.50f, -0.4f), // noon
            new DayKey(0.730f, new Color(0.834f, 0.850f, 0.867f),  0.970f, 0.40f, 0.50f, 0f, 0.05f, 0.00f, 0.80f, 2.30f, -0.3f),
            new DayKey(0.800f, new Color(0.794f, 0.810f, 0.826f),  0.590f, 0.33f, 0.60f, 0f, 0.32f, 0.00f, 1.20f, 1.70f, 0.1f), // dusk
            new DayKey(0.828f, new Color(0.736f, 0.751f, 0.766f),  0.310f, 0.00f, 0.45f, 0f, 0.55f, 0.00f, 1.25f, 1.20f, 0.45f), // sunset
            new DayKey(0.850f, s_twilightTint,                     0.120f, 0.00f, 0.20f, 0f, 0.82f, 0.40f, 1.20f, 0.60f, 1.0f), // last light
            new DayKey(0.880f, s_nightTint,                        0.060f, 0.00f, 0.00f, 1f, 1.00f, 1.00f, 1.10f, 0.34f, 1.5f),
        };

        /// <summary>The look of the world at a time of day (0..1, wraps around).</summary>
        public static AtmosphereState Evaluate(float time)
        {
            time = Mathf.Repeat(time, 1f);
            DayKey key = Blend(time);

            var state = new AtmosphereState { Time = time };
            state.SunDirection = SunDirection(time);
            state.MoonDirection = MoonDirection(time);

            Color tint = key.Tint;
            Color pale = Color.Lerp(tint, Color.white, 0.25f);
            float brightness = key.Brightness;

            state.SkyZenith = tint * (brightness * 0.72f);
            state.SkyHorizon = pale * brightness;
            state.SkyUpper = Color.Lerp(pale * (brightness * 1.55f), tint * (brightness * 0.4f), key.Stars);
            state.SkyGround = tint * s_groundTint * (brightness * 0.13f);

            state.SunGlow = s_sunGlowColor * (key.SunGlow * brightness);
            state.SunSide = 0.12f * (1f - key.Darkness);
            state.MoonGlow = s_moonColor * (key.Moon * MoonGlowBrightness);
            state.MoonDisc = MoonDiscBrightness;
            // Below zero no cloud is thin enough to open: the deck stays closed by day, and only
            // the night, when the stars are out, gets a few gaps.
            state.CloudGaps = Mathf.Lerp(-0.25f, 0.17f, key.Stars);
            state.Stars = key.Stars;

            float sunLight = key.SunLight * brightness;
            float moonLight = key.Moon * MoonLightIntensity;
            state.MoonIsLight = moonLight > sunLight;
            state.LightDirection = RaiseAboveHorizon(state.MoonIsLight ? state.MoonDirection : state.SunDirection, MinLightElevation);
            state.LightColor = state.MoonIsLight ? s_moonLightColor : s_sunLightColor;
            state.LightIntensity = Mathf.Max(sunLight, moonLight);

            state.FogColor = Color.Lerp(tint, pale, 0.5f) * (brightness * FogBrightness);
            Color fogFromSun = state.SunGlow * 0.55f;
            Color fogFromMoon = state.MoonGlow * 0.5f;
            bool moonLightsFog = fogFromMoon.maxColorComponent > fogFromSun.maxColorComponent;
            state.FogLightColor = moonLightsFog ? fogFromMoon : fogFromSun;
            state.FogLightDirection = moonLightsFog ? state.MoonDirection : state.SunDirection;
            state.FogScale = key.Fog;

            state.Beacon = key.Beacon;
            state.Darkness = key.Darkness;
            state.Exposure = key.Exposure;
            return state;
        }

        /// <summary>Unit vector toward the sun at a time of day.</summary>
        public static Vector3 SunDirection(float time)
        {
            return OnArc(DayPhase(time), SunRiseAzimuth, SunPeakElevation);
        }

        /// <summary>Unit vector toward the moon, which is up while the sun is down.</summary>
        public static Vector3 MoonDirection(float time)
        {
            float phase = DayPhase(time) + 1f;
            return OnArc(phase >= 2f ? phase - 2f : phase, MoonRiseAzimuth, MoonPeakElevation);
        }

        // 0 at sunrise, 1 at sunset, 2 at the next sunrise: day and night each run at their own pace.
        private static float DayPhase(float time)
        {
            time = Mathf.Repeat(time, 1f);
            if (time >= Sunrise && time < Sunset)
            {
                return (time - Sunrise) / (Sunset - Sunrise);
            }

            float sinceSunset = Mathf.Repeat(time - Sunset, 1f);
            return 1f + sinceSunset / (1f - (Sunset - Sunrise));
        }

        // A body on a tilted circle: phase 0 on the horizon where it rises, 0.5 at its peak,
        // 1 where it sets, 1..2 below the horizon.
        private static Vector3 OnArc(float phase, float riseAzimuth, float peakElevation)
        {
            float angle = phase * Mathf.PI;
            float peak = peakElevation * Mathf.Deg2Rad;
            Vector3 rise = Horizontal(riseAzimuth);
            Vector3 top = Vector3.up * Mathf.Sin(peak) + Horizontal(riseAzimuth + 90f) * Mathf.Cos(peak);
            return (rise * Mathf.Cos(angle) + top * Mathf.Sin(angle)).normalized;
        }

        // Azimuth in degrees from north (+Z) toward east (+X).
        private static Vector3 Horizontal(float azimuth)
        {
            float radians = azimuth * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        }

        private static Vector3 RaiseAboveHorizon(Vector3 direction, float minElevation)
        {
            float minY = Mathf.Sin(minElevation * Mathf.Deg2Rad);
            if (direction.y >= minY)
            {
                return direction;
            }

            var flat = new Vector3(direction.x, 0f, direction.z);
            flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
            return flat * Mathf.Sqrt(1f - minY * minY) + Vector3.up * minY;
        }

        private static DayKey Blend(float time)
        {
            int count = s_keys.Length;
            for (int i = 0; i < count; i++)
            {
                DayKey from = s_keys[i];
                bool last = i == count - 1;
                DayKey to = last ? s_keys[0] : s_keys[i + 1];
                float end = last ? 1f + to.Time : to.Time;
                if (time >= from.Time && time < end)
                {
                    float t = Mathf.InverseLerp(from.Time, end, time);
                    return DayKey.Lerp(from, to, t, time);
                }
            }

            return s_keys[0];
        }
    }
}
