using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>Plays short sounds at points in the world from a small pool of 3D sources that lives in the scene.</summary>
    public static class OneShotAudio
    {
        private const int PoolSize = 16;

        private static AudioSource[] s_pool;
        private static int s_next;
        private static bool s_subscribedToOriginShift;

        /// <summary>Plays <paramref name="clip"/> at <paramref name="position"/>, fading out linearly to <paramref name="maxDistance"/>.</summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume, float pitch, float maxDistance, float minDistance = 1.5f)
        {
            if (clip == null)
            {
                return;
            }

            AudioSource source = Next();
            source.transform.position = position;
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.minDistance = minDistance;
            source.maxDistance = Mathf.Max(minDistance + 0.1f, maxDistance);
            source.Play();
        }

        private static AudioSource Next()
        {
            if (s_pool == null || s_pool[0] == null)
            {
                CreatePool();
            }

            // A free source if there is one, otherwise the oldest is cut short.
            for (int i = 0; i < PoolSize; i++)
            {
                AudioSource candidate = s_pool[(s_next + i) % PoolSize];
                if (!candidate.isPlaying)
                {
                    s_next = (s_next + i + 1) % PoolSize;
                    return candidate;
                }
            }

            AudioSource oldest = s_pool[s_next];
            s_next = (s_next + 1) % PoolSize;
            return oldest;
        }

        private static void CreatePool()
        {
            var root = new GameObject("OneShotAudio");
            s_pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var child = new GameObject("Source " + i);
                child.transform.SetParent(root.transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.dopplerLevel = 0f;
                s_pool[i] = source;
            }

            if (!s_subscribedToOriginShift)
            {
                WorldEvents.OriginShifted += OnOriginShifted;
                s_subscribedToOriginShift = true;
            }

            s_next = 0;
        }

        private static void OnOriginShifted(Vector3 offset)
        {
            if (s_pool == null)
            {
                return;
            }

            for (int i = 0; i < s_pool.Length; i++)
            {
                if (s_pool[i] != null)
                {
                    s_pool[i].transform.position += offset;
                }
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            if (s_subscribedToOriginShift)
            {
                WorldEvents.OriginShifted -= OnOriginShifted;
            }

            s_pool = null;
            s_next = 0;
            s_subscribedToOriginShift = false;
        }
    }
}
