using System.Collections.Generic;
using LabyrinthOfEndless.Audio;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Audio
{
    /// <summary>Files holding several sounds are cut into single ones, with clicks kept as part of a step and peaks evened out.</summary>
    public sealed class AudioSlicerTests
    {
        private const int Rate = 1000;

        [Test]
        public void ToMono_AveragesTheChannels()
        {
            float[] mono = AudioSlicer.ToMono(new[] { 1f, 0f, 0.5f, 0.5f }, 2);
            Assert.That(mono, Is.EqualTo(new[] { 0.5f, 0.5f }));
        }

        [Test]
        public void TwoSteps_WithAClickBetween_BecomeTwoSounds()
        {
            float[] signal = Silence(2f);
            Loud(signal, 0.10f, 0.20f, 0.8f);
            Loud(signal, 0.45f, 0.46f, 0.8f);
            Loud(signal, 1.00f, 1.25f, 0.4f);

            List<Vector2Int> segments = AudioSlicer.Segments(signal, Rate, 0.06f, 0.6f, false);

            Assert.That(segments.Count, Is.EqualTo(2), "the click belongs to the first step");
            Assert.That(segments[0].x, Is.EqualTo(Samples(0.1f - AudioSlicer.LeadSeconds)).Within(10));
            Assert.That(segments[0].x + segments[0].y, Is.LessThanOrEqualTo(Samples(1f)), "the first sound stops before the second");
            Assert.That(segments[1].x, Is.EqualTo(Samples(1f - AudioSlicer.LeadSeconds)).Within(10));
            Assert.That(segments[1].y, Is.LessThanOrEqualTo(Samples(0.6f)), "no sound runs past the limit");
        }

        [Test]
        public void FirstOnly_KeepsOneSound_AndShortTransientsStillCount()
        {
            float[] signal = Silence(2f);
            Loud(signal, 0.05f, 0.06f, 0.9f);
            Loud(signal, 0.80f, 0.81f, 0.9f);

            List<Vector2Int> all = AudioSlicer.Segments(signal, Rate, 0.06f, 1.2f, false);
            List<Vector2Int> first = AudioSlicer.Segments(signal, Rate, 0.06f, 1.2f, true);

            Assert.That(all.Count, Is.EqualTo(1), "a file of short clicks is one sound from its first click");
            Assert.That(first.Count, Is.EqualTo(1));
            Assert.That(first[0].x + first[0].y, Is.LessThan(Samples(0.8f)), "a second ricochet is not part of the first");
        }

        [Test]
        public void Cut_FadesBothEnds_AndNormalize_RespectsTheGainLimit()
        {
            float[] flat = new float[100];
            for (int i = 0; i < flat.Length; i++)
            {
                flat[i] = 0.1f;
            }

            float[] cut = AudioSlicer.Cut(flat, 10, 50, 5);
            Assert.That(cut.Length, Is.EqualTo(50));
            Assert.That(cut[0], Is.EqualTo(0f));
            Assert.That(cut[49], Is.EqualTo(0f));
            Assert.That(cut[25], Is.EqualTo(0.1f));

            AudioSlicer.NormalizePeak(cut, 0.9f, 4f);
            Assert.That(AudioSlicer.Peak(cut), Is.EqualTo(0.4f).Within(0.0001f), "a quiet sound is lifted by at most the limit");

            float[] loud = { 0.5f, -0.5f };
            AudioSlicer.NormalizePeak(loud, 0.9f, 4f);
            Assert.That(AudioSlicer.Peak(loud), Is.EqualTo(0.9f).Within(0.0001f));
        }

        private static float[] Silence(float seconds) => new float[Samples(seconds)];

        private static void Loud(float[] signal, float from, float to, float amplitude)
        {
            for (int i = Samples(from); i < Samples(to); i++)
            {
                signal[i] = (i & 1) == 0 ? amplitude : -amplitude;
            }
        }

        private static int Samples(float seconds) => Mathf.RoundToInt(seconds * Rate);
    }
}
