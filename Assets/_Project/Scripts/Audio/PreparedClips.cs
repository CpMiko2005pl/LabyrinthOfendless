using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>
    /// Turns sound files into clips ready to play: each separate sound cut out on its own, mixed to
    /// mono for 3D playback at the mastered level. Built once per file and kept for the
    /// session. Files whose samples cannot be read (streamed or compressed in memory) are used as they are.
    /// </summary>
    public static class PreparedClips
    {
        public const float MinBurstSeconds = 0.06f;
        private const float TargetPeak = 0.89125f;
        public const float FadeSeconds = 0.004f;

        private static readonly Dictionary<(int, bool, float), AudioClip[]> s_cache = new Dictionary<(int, bool, float), AudioClip[]>();
        private static readonly Dictionary<(int, float, float), AudioClip> s_segments = new Dictionary<(int, float, float), AudioClip>();
        private static readonly List<AudioClip> s_created = new List<AudioClip>();

        public static AudioClip[] Prepare(AudioClip[] sources, bool firstSoundOnly, float maxSeconds)
        {
            var clips = new List<AudioClip>();
            if (sources != null)
            {
                foreach (AudioClip source in sources)
                {
                    clips.AddRange(Prepare(source, firstSoundOnly, maxSeconds));
                }
            }

            return clips.ToArray();
        }

        public static AudioClip[] Prepare(AudioClip source, bool firstSoundOnly, float maxSeconds)
        {
            if (source == null)
            {
                return new AudioClip[0];
            }

            var key = (source.GetInstanceID(), firstSoundOnly, maxSeconds);
            if (!s_cache.TryGetValue(key, out AudioClip[] clips))
            {
                float[] mono = ReadMono(source);
                if (mono == null)
                {
                    clips = new[] { source };
                }
                else
                {
                    List<Vector2Int> segments = AudioSlicer.Segments(mono, source.frequency, MinBurstSeconds, maxSeconds, firstSoundOnly);
                    clips = new AudioClip[segments.Count];
                    for (int i = 0; i < segments.Count; i++)
                    {
                        clips[i] = Create($"{source.name}#{i}", mono, segments[i].x, segments[i].y, source.frequency);
                    }
                }

                s_cache[key] = clips;
            }

            return clips;
        }

        /// <summary>One stretch of a file, given in seconds, as its own mono clip. Null if it cannot be read.</summary>
        public static AudioClip Segment(AudioClip source, float startSeconds, float lengthSeconds)
        {
            if (source == null || lengthSeconds <= 0f)
            {
                return null;
            }

            var key = (source.GetInstanceID(), startSeconds, lengthSeconds);
            if (!s_segments.TryGetValue(key, out AudioClip clip))
            {
                float[] mono = ReadMono(source);
                clip = mono == null ? null : Create(source.name + "#segment", mono,
                    Mathf.RoundToInt(startSeconds * source.frequency), Mathf.RoundToInt(lengthSeconds * source.frequency), source.frequency);
                s_segments[key] = clip;
            }

            return clip;
        }

        private static AudioClip[] s_wetSources;
        private static AudioClip[] s_wading;

        // A short cut of the recorded splash, without synthesizing noise or drops at runtime.
        public static AudioClip[] WadingSteps(AudioClip[] sources)
        {
            if (s_wetSources == sources && s_wading != null && s_wading.Length > 0
                && !System.Array.Exists(s_wading, clip => clip == null)) return s_wading;
            var clips = new List<AudioClip>();
            foreach (AudioClip source in sources)
            {
                if (source == null) continue;
                float[] samples = ReadMono(source);
                if (samples == null) continue;
                int length = Mathf.RoundToInt(source.frequency * 0.48f);
                System.Array.Resize(ref samples, length);
                for (int i = 0; i < length; i++) samples[i] *= 0.5f;
                clips.Add(Create(source.name + "#splash", samples, 0, length, source.frequency));
            }
            s_wetSources = sources;
            return s_wading = clips.ToArray();
        }

        private static float[] ReadMono(AudioClip source)
        {
            if (source.loadType != AudioClipLoadType.DecompressOnLoad)
            {
                return null;
            }

            if (source.loadState == AudioDataLoadState.Unloaded)
            {
                source.LoadAudioData();
            }

            var data = new float[source.samples * source.channels];
            return data.Length > 0 && source.GetData(data, 0) ? AudioSlicer.ToMono(data, source.channels) : null;
        }

        private static AudioClip Create(string name, float[] mono, int start, int length, int frequency)
        {
            float[] samples = AudioSlicer.Cut(mono, start, length, Mathf.RoundToInt(FadeSeconds * frequency));
            AudioSlicer.NormalizePeak(samples, TargetPeak, 1f);
            AudioClip clip = AudioClip.Create(name, Mathf.Max(1, samples.Length), 1, frequency, false);
            if (samples.Length > 0)
            {
                clip.SetData(samples, 0);
            }

            s_created.Add(clip);
            return clip;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            foreach (AudioClip clip in s_created)
            {
                if (clip != null)
                {
                    Object.Destroy(clip);
                }
            }

            s_wetSources = null;
            s_wading = null;
            s_created.Clear();
            s_cache.Clear();
            s_segments.Clear();
        }
    }
}
