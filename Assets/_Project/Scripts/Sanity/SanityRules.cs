using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Sanity
{
    /// <summary>
    /// The curve of sanity: how fast it falls and comes back for what the player is exposed to,
    /// and how strong and how frequent each hallucination is at a given sanity. Pure functions,
    /// so the curve is tested without a scene.
    /// </summary>
    public static class SanityRules
    {
        // Losses per second at full exposure. Deep night without any light takes a clear head
        // to the first phantom steps in about 2.7 minutes and to the figure in under 5; a whole
        // unlit night (10 minutes) empties it.
        public const float DarknessLoss = 0.0025f;
        public const float DreadLoss = 0.010f;
        public const float CorpseLoss = 0.003f;

        /// <summary>One-off loss when a body comes into sight for the first time.</summary>
        public const float CorpseShock = 0.04f;

        // Gains per second. A fire is the fastest way back (about 2 minutes beside it from the
        // figure threshold to clear); a barred hideout comes next, then daylight.
        public const float FireGain = 0.008f;
        public const float BarredGain = 0.007f;
        public const float HideoutGain = 0.004f;
        public const float DayGain = 0.003f;

        /// <summary>Darkness below which the night does not weigh at all (dawn and dusk are about 0.3).</summary>
        public const float GloomStart = 0.35f;

        /// <summary>Darkness from which the night weighs fully.</summary>
        public const float GloomFull = 0.85f;

        /// <summary>Darkness below which it is full day for recovery.</summary>
        public const float DayFull = 0.05f;

        /// <summary>Darkness from which daylight no longer helps.</summary>
        public const float DayEnd = 0.35f;

        /// <summary>
        /// How much the dark weighs on the mind, 0..1: nothing by day, at dawn and dusk or in a
        /// hideout room, full in deep night; any light (flashlight, flare, fire) lifts it.
        /// </summary>
        public static float Gloom(in SanityInputs inputs)
        {
            if (inputs.InHideout)
            {
                return 0f;
            }

            float dark = Smooth(GloomStart, GloomFull, inputs.Darkness);
            return dark * (1f - Mathf.Clamp01(inputs.Light));
        }

        /// <summary>Daylight for recovery, 0..1: 1 by day, 0 from dusk on.</summary>
        public static float Daylight(float darkness)
        {
            return 1f - Smooth(DayFull, DayEnd, darkness);
        }

        /// <summary>Sanity lost per second, never negative.</summary>
        public static float Loss(in SanityInputs inputs)
        {
            float dread = Mathf.Clamp01(inputs.Dread);
            return DarknessLoss * Gloom(inputs) + DreadLoss * dread * dread + CorpseLoss * Mathf.Clamp01(inputs.Corpse);
        }

        /// <summary>
        /// Sanity regained per second, never negative: the best of fire, hideout and daylight
        /// (they do not add up), damped while Ono is felt.
        /// </summary>
        public static float Gain(in SanityInputs inputs)
        {
            float gain = FireGain * Mathf.Clamp01(inputs.Fire);
            if (inputs.InHideout)
            {
                gain = Mathf.Max(gain, inputs.Barred ? BarredGain : HideoutGain);
            }

            gain = Mathf.Max(gain, DayGain * Daylight(inputs.Darkness));
            return gain * (1f - Mathf.Clamp01(inputs.Dread));
        }

        /// <summary>Change of sanity per second: positive while recovering.</summary>
        public static float Rate(in SanityInputs inputs)
        {
            return Gain(inputs) - Loss(inputs);
        }

        /// <summary>Sanity after <paramref name="deltaTime"/> seconds of exposure, kept in 0..1.</summary>
        public static float Step(float value, in SanityInputs inputs, float deltaTime)
        {
            return Mathf.Clamp01(value + Rate(inputs) * Mathf.Max(0f, deltaTime));
        }

        /// <summary>Seconds a constant exposure takes to bring sanity from <paramref name="from"/> to <paramref name="to"/>; infinity if it never does.</summary>
        public static float SecondsBetween(float from, float to, in SanityInputs inputs)
        {
            float rate = Rate(inputs);
            float change = to - from;
            if (Mathf.Approximately(change, 0f))
            {
                return 0f;
            }

            if (rate == 0f || Mathf.Sign(rate) != Mathf.Sign(change))
            {
                return float.PositiveInfinity;
            }

            return change / rate;
        }

        // ---- Hallucinations ----

        /// <summary>Strength of the swaying picture, 0..1, eased in so it starts barely noticeable.</summary>
        public static float Sway(float sanity)
        {
            float below = Core.Sanity.Below(sanity, Core.Sanity.SwayBelow);
            return below * below * (3f - 2f * below);
        }

        /// <summary>Strength of the phantom steps, 0..1.</summary>
        public static float PhantomSteps(float sanity)
        {
            return Core.Sanity.Below(sanity, Core.Sanity.PhantomStepsBelow);
        }

        /// <summary>Strength of the whispers, 0..1.</summary>
        public static float Whispers(float sanity)
        {
            return Core.Sanity.Below(sanity, Core.Sanity.WhispersBelow);
        }

        /// <summary>Strength of the figure at the edge of sight, 0..1.</summary>
        public static float Figure(float sanity)
        {
            return Core.Sanity.Below(sanity, Core.Sanity.FigureBelow);
        }

        /// <summary>
        /// Seconds until the next hallucination of a kind: <paramref name="longest"/> just below its
        /// threshold, <paramref name="shortest"/> at no sanity, spread ±30 % by <paramref name="random01"/>.
        /// Infinity while the strength is zero.
        /// </summary>
        public static float Interval(float strength, float shortest, float longest, float random01)
        {
            if (strength <= 0f)
            {
                return float.PositiveInfinity;
            }

            float mean = Mathf.Lerp(longest, shortest, Mathf.Clamp01(strength));
            return mean * (0.7f + 0.6f * Mathf.Clamp01(random01));
        }

        /// <summary>Lens distortion of the sway at <paramref name="time"/>: two slow, out-of-step waves, at most ±<paramref name="amplitude"/>.</summary>
        public static float SwayWave(float strength, float time, float amplitude)
        {
            float wave = 0.62f * Mathf.Sin(time * 0.53f) + 0.38f * Mathf.Sin(time * 1.31f + 1.7f);
            return Mathf.Clamp01(strength) * amplitude * wave;
        }

        private static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
