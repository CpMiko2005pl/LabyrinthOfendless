using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Weapons.Editor
{
    /// <summary>
    /// Finds where the loud parts of a clip start. The CC0 sound set has files that hold several
    /// shots or clicks in a row, and files that open with silence; this tells them apart.
    /// </summary>
    internal static class AudioClipBursts
    {
        private const float ThresholdOfPeak = 0.2f;
        private const float WindowSeconds = 0.01f;
        private const float GapSeconds = 0.12f;

        /// <summary>Start times in seconds of loud stretches separated by quiet gaps. Null if the samples cannot be read.</summary>
        public static List<float> Starts(AudioClip clip)
        {
            var data = new float[clip.samples * clip.channels];
            if (data.Length == 0 || !clip.GetData(data, 0))
            {
                return null;
            }

            float peak = 0f;
            foreach (float sample in data)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            var starts = new List<float>();
            float threshold = peak * ThresholdOfPeak;
            int window = Mathf.Max(1, Mathf.RoundToInt(clip.frequency * WindowSeconds));
            int gapWindows = Mathf.CeilToInt(GapSeconds / WindowSeconds);
            int quietWindows = int.MaxValue;
            for (int start = 0; start + window <= clip.samples; start += window)
            {
                float loudest = 0f;
                for (int i = start * clip.channels; i < (start + window) * clip.channels; i++)
                {
                    loudest = Mathf.Max(loudest, Mathf.Abs(data[i]));
                }

                if (loudest >= threshold)
                {
                    if (quietWindows >= gapWindows)
                    {
                        starts.Add((float)start / clip.frequency);
                    }

                    quietWindows = 0;
                }
                else if (quietWindows < int.MaxValue)
                {
                    quietWindows++;
                }
            }

            return starts;
        }
    }
}
