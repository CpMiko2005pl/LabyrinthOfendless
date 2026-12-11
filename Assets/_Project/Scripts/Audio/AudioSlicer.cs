using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>
    /// Sample-level work on sound files without any Unity objects: mixing to mono, finding the
    /// separate sounds in a file that holds several, cutting them out and evening their peaks.
    /// Positions and lengths are in samples.
    /// </summary>
    public static class AudioSlicer
    {
        public const float ThresholdOfPeak = 0.2f;
        public const float WindowSeconds = 0.01f;
        public const float GapSeconds = 0.12f;
        public const float LeadSeconds = 0.005f;
        public const float TailSeconds = 0.45f;

        public static float[] ToMono(float[] interleaved, int channels)
        {
            if (channels <= 1)
            {
                return (float[])interleaved.Clone();
            }

            var mono = new float[interleaved.Length / channels];
            for (int i = 0; i < mono.Length; i++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++)
                {
                    sum += interleaved[i * channels + c];
                }

                mono[i] = sum / channels;
            }

            return mono;
        }

        /// <summary>
        /// Loud stretches (above <see cref="ThresholdOfPeak"/> of the file's peak) separated by at
        /// least <see cref="GapSeconds"/> of quiet. Each is (first sample, sample after the last loud window).
        /// </summary>
        public static List<Vector2Int> FindBursts(float[] mono, int frequency)
        {
            var bursts = new List<Vector2Int>();
            float peak = Peak(mono);
            if (peak <= 0f)
            {
                return bursts;
            }

            float threshold = peak * ThresholdOfPeak;
            int window = Mathf.Max(1, Mathf.RoundToInt(frequency * WindowSeconds));
            int gap = Mathf.RoundToInt(frequency * GapSeconds);
            int start = -1;
            int lastLoudEnd = -1;
            for (int s = 0; s < mono.Length; s += window)
            {
                int end = Mathf.Min(mono.Length, s + window);
                float loudest = 0f;
                for (int i = s; i < end; i++)
                {
                    loudest = Mathf.Max(loudest, Mathf.Abs(mono[i]));
                }

                if (loudest < threshold)
                {
                    continue;
                }

                if (start < 0 || s - lastLoudEnd >= gap)
                {
                    if (start >= 0)
                    {
                        bursts.Add(new Vector2Int(start, lastLoudEnd));
                    }

                    start = s;
                }

                lastLoudEnd = end;
            }

            if (start >= 0)
            {
                bursts.Add(new Vector2Int(start, lastLoudEnd));
            }

            return bursts;
        }

        /// <summary>
        /// The single sounds in a file, as (start, length). Bursts shorter than
        /// <paramref name="minBurstSeconds"/> are clicks that belong to the sound before them; a file
        /// with nothing longer counts as one sound starting at its first click. Each sound runs from
        /// just before its burst for up to <see cref="TailSeconds"/> after it, stopping before the
        /// next sound and after <paramref name="maxSeconds"/>.
        /// </summary>
        public static List<Vector2Int> Segments(float[] mono, int frequency, float minBurstSeconds, float maxSeconds, bool firstOnly)
        {
            var segments = new List<Vector2Int>();
            List<Vector2Int> bursts = FindBursts(mono, frequency);
            if (bursts.Count == 0)
            {
                segments.Add(new Vector2Int(0, Mathf.Min(mono.Length, Mathf.RoundToInt(maxSeconds * frequency))));
                return segments;
            }

            int minBurst = Mathf.RoundToInt(minBurstSeconds * frequency);
            var kept = bursts.FindAll(b => b.y - b.x >= minBurst);
            if (kept.Count == 0 || firstOnly)
            {
                kept = new List<Vector2Int> { kept.Count > 0 ? kept[0] : bursts[0] };
            }

            int lead = Mathf.RoundToInt(LeadSeconds * frequency);
            int tail = Mathf.RoundToInt(TailSeconds * frequency);
            int max = Mathf.RoundToInt(maxSeconds * frequency);
            for (int i = 0; i < kept.Count; i++)
            {
                int start = Mathf.Max(0, kept[i].x - lead);
                int end = Mathf.Min(mono.Length, Mathf.Min(kept[i].y + tail, start + max));
                if (i + 1 < kept.Count)
                {
                    end = Mathf.Min(end, kept[i + 1].x - lead);
                }

                if (end > start)
                {
                    segments.Add(new Vector2Int(start, end - start));
                }
            }

            return segments;
        }

        /// <summary>A copy of part of the samples with short linear fades at both ends, so the cut does not click.</summary>
        public static float[] Cut(float[] mono, int start, int length, int fadeSamples)
        {
            start = Mathf.Clamp(start, 0, mono.Length);
            length = Mathf.Clamp(length, 0, mono.Length - start);
            var cut = new float[length];
            System.Array.Copy(mono, start, cut, 0, length);

            int fade = Mathf.Min(fadeSamples, length / 2);
            for (int i = 0; i < fade; i++)
            {
                float gain = (float)i / fade;
                cut[i] *= gain;
                cut[length - 1 - i] *= gain;
            }

            return cut;
        }

        /// <summary>Scales the samples so their peak reaches <paramref name="targetPeak"/>, by no more than <paramref name="maxGain"/>.</summary>
        public static void NormalizePeak(float[] samples, float targetPeak, float maxGain)
        {
            float peak = Peak(samples);
            if (peak <= 0f)
            {
                return;
            }

            float gain = Mathf.Min(maxGain, targetPeak / peak);
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] *= gain;
            }
        }

        public static float Peak(float[] samples)
        {
            float peak = 0f;
            foreach (float sample in samples)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            return peak;
        }
    }
}
