using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Lightning and thunder as numbers: how often it strikes, how far away, how the flash
    /// flickers, and how late, loud and dull the thunder arrives. Pure functions.
    /// </summary>
    public static class LightningModel
    {
        /// <summary>Speed of sound in air, metres per second.</summary>
        public const float SpeedOfSound = 343f;

        /// <summary>A flash is over after this many seconds.</summary>
        public const float FlashSeconds = 0.9f;

        /// <summary>Below this storm strength no lightning strikes.</summary>
        public const float MinStorm = 0.2f;

        /// <summary>Strikes closer than this crack before they rumble.</summary>
        public const float CloseDistance = 900f;

        // How long one stroke takes to reach its full brightness, seconds.
        private const float StrokeRise = 0.012f;

        private const float MinInterval = 3f;

        /// <summary>Seconds between the flash and the thunder.</summary>
        public static float ThunderDelay(float distance)
        {
            return Mathf.Max(0f, distance) / SpeedOfSound;
        }

        /// <summary>Mean seconds between strikes at a storm strength, or infinity below <see cref="MinStorm"/>.</summary>
        public static float MeanInterval(float storm)
        {
            if (storm < MinStorm)
            {
                return float.PositiveInfinity;
            }

            float t = Mathf.InverseLerp(MinStorm, 1f, storm);
            return Mathf.Lerp(60f, 11f, t);
        }

        /// <summary>Seconds until the next strike for a roll in 0..1 (strikes come at random, not on a beat).</summary>
        public static float NextInterval(float storm, float roll)
        {
            float mean = MeanInterval(storm);
            if (float.IsPositiveInfinity(mean))
            {
                return mean;
            }

            float wait = -Mathf.Log(1f - Mathf.Clamp(roll, 0f, 0.999f)) * mean;
            return Mathf.Max(MinInterval, wait);
        }

        /// <summary>A new strike somewhere around the player. Stronger storms strike closer more often.</summary>
        public static LightningStrike Create(ref WeatherRandom random, float storm)
        {
            float roll = random.NextFloat();
            float distance;
            if (roll < 0.08f * Mathf.Clamp01(storm))
            {
                distance = random.Range(180f, 600f);
            }
            else if (roll < 0.35f)
            {
                distance = random.Range(600f, 1600f);
            }
            else
            {
                distance = random.Range(1600f, 5500f);
            }

            float azimuth = random.Range(0f, 2f * Mathf.PI);
            // Far flashes light the cloud base low over the horizon, near ones the sky overhead.
            float elevation = Mathf.Lerp(48f, 12f, Mathf.InverseLerp(300f, 4000f, distance)) + random.Range(-6f, 6f);
            float up = Mathf.Sin(elevation * Mathf.Deg2Rad);
            float flat = Mathf.Cos(elevation * Mathf.Deg2Rad);

            return new LightningStrike
            {
                Direction = new Vector3(Mathf.Sin(azimuth) * flat, up, Mathf.Cos(azimuth) * flat),
                Distance = distance,
                Brightness = Mathf.Clamp(1.2f - distance / 5000f, 0.3f, 1f),
                Seed = random.NextUInt(),
            };
        }

        /// <summary>
        /// Brightness of a flash <paramref name="seconds"/> after it began, 0..1: one to four
        /// strokes a few hundredths of a second apart, each a sharp rise and a quick fall,
        /// over a faint glow that dies with the last of them.
        /// </summary>
        public static float Flash(in LightningStrike strike, float seconds)
        {
            if (seconds < 0f || seconds > FlashSeconds)
            {
                return 0f;
            }

            var random = new WeatherRandom(strike.Seed);
            int strokes = 1 + (int)(random.NextFloat() * 3.999f);
            float start = 0f;
            float amplitude = 1f;
            float light = 0f;
            for (int i = 0; i < strokes; i++)
            {
                float decay = random.Range(0.035f, 0.08f);
                float since = seconds - start;
                if (since >= 0f)
                {
                    // Up to full brightness in 12 ms, then falling away.
                    float stroke = since < StrokeRise
                        ? since / StrokeRise
                        : Mathf.Exp(-(since - StrokeRise) / decay);
                    light = Mathf.Max(light, amplitude * stroke);
                }

                start += random.Range(0.06f, 0.18f);
                amplitude = Mathf.Min(1f, amplitude * random.Range(0.5f, 1.05f));
            }

            float afterglow = 0.12f * Mathf.Clamp01(seconds / 0.02f) * Mathf.Clamp01((FlashSeconds - seconds) / 0.4f);
            return Mathf.Clamp01(Mathf.Max(light, afterglow) * strike.Brightness);
        }

        /// <summary>How loud the thunder is at the player, 0..1.</summary>
        public static float ThunderVolume(float distance)
        {
            return Mathf.Clamp01(1.15f / (1f + Mathf.Max(0f, distance) / 900f));
        }

        /// <summary>
        /// Cut-off of the low-pass filter for the thunder, in hertz: the air swallows the
        /// crack of a far strike and leaves only the rumble.
        /// </summary>
        public static float ThunderCutoff(float distance)
        {
            return Mathf.Clamp(20000f * Mathf.Exp(-Mathf.Max(0f, distance) / 1100f), 450f, 20000f);
        }
    }
}
