using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The look of one moment of the day. <see cref="DayCycle"/> holds a list of them and
    /// blends between neighbours. Colours are linear.
    /// </summary>
    internal readonly struct DayKey
    {
        /// <summary>Time of day, 0..1 (0 midnight, 0.5 noon).</summary>
        public readonly float Time;

        /// <summary>Hue of the overcast: sky, fog and ambient light all take it.</summary>
        public readonly Color Tint;

        /// <summary>Brightness of the cloud deck near the horizon, before tonemapping.</summary>
        public readonly float Brightness;

        /// <summary>Direct sunlight, as a share of <see cref="Brightness"/>.</summary>
        public readonly float SunLight;

        /// <summary>Glow of the sun behind the clouds, as a share of <see cref="Brightness"/>.</summary>
        public readonly float SunGlow;

        /// <summary>Moonlight and the glow of the moon, 0..1.</summary>
        public readonly float Moon;

        /// <summary>0 by day, 1 in deep night. Published through Atmosphere.Darkness.</summary>
        public readonly float Darkness;

        /// <summary>Visibility of the stars in the gaps between the clouds, 0..1.</summary>
        public readonly float Stars;

        /// <summary>Multiplier of the fog density.</summary>
        public readonly float Fog;

        /// <summary>Brightness of the Beacon, before tonemapping.</summary>
        public readonly float Beacon;

        /// <summary>Exposure of the final image, in stops.</summary>
        public readonly float Exposure;

        public DayKey(float time, Color tint, float brightness, float sunLight, float sunGlow, float moon,
            float darkness, float stars, float fog, float beacon, float exposure)
        {
            Time = time;
            Tint = tint;
            Brightness = brightness;
            SunLight = sunLight;
            SunGlow = sunGlow;
            Moon = moon;
            Darkness = darkness;
            Stars = stars;
            Fog = fog;
            Beacon = beacon;
            Exposure = exposure;
        }

        public static DayKey Lerp(in DayKey a, in DayKey b, float t, float time)
        {
            return new DayKey(
                time,
                Color.LerpUnclamped(a.Tint, b.Tint, t),
                Mathf.LerpUnclamped(a.Brightness, b.Brightness, t),
                Mathf.LerpUnclamped(a.SunLight, b.SunLight, t),
                Mathf.LerpUnclamped(a.SunGlow, b.SunGlow, t),
                Mathf.LerpUnclamped(a.Moon, b.Moon, t),
                Mathf.LerpUnclamped(a.Darkness, b.Darkness, t),
                Mathf.LerpUnclamped(a.Stars, b.Stars, t),
                Mathf.LerpUnclamped(a.Fog, b.Fog, t),
                Mathf.LerpUnclamped(a.Beacon, b.Beacon, t),
                Mathf.LerpUnclamped(a.Exposure, b.Exposure, t));
        }
    }
}
