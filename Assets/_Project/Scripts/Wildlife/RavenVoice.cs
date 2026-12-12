using UnityEngine;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>
    /// The ravens' sounds: a small pool of 3D sources that lives under the field, with a
    /// logarithmic roll-off, so a flock rising nearby is a burst of wings and calls and a far
    /// one a faint clatter. Nothing is allocated after the pool is made.
    /// </summary>
    public sealed class RavenVoice
    {
        public const int PoolSize = 10;

        /// <summary>Full loudness this close, metres; the sound halves with every doubling of distance beyond.</summary>
        public const float NearDistance = 5f;

        /// <summary>Silent beyond this, metres.</summary>
        public const float FarDistance = 170f;

        private readonly AudioSource[] _sources = new AudioSource[PoolSize];
        private int _next;

        public RavenVoice(Transform parent)
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var child = new GameObject("Raven Voice " + i);
                child.transform.SetParent(parent, false);
                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = NearDistance;
                source.maxDistance = FarDistance;
                source.dopplerLevel = 0f;
                source.spread = 40f;
                _sources[i] = source;
            }
        }

        public void Play(AudioClip clip, Vector3 position, float volume, float pitch)
        {
            if (clip == null || volume <= 0.001f)
            {
                return;
            }

            AudioSource source = Next();
            source.transform.position = position;
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume);
            source.pitch = pitch;
            source.Play();
        }

        public void Shift(Vector3 offset)
        {
            for (int i = 0; i < PoolSize; i++)
            {
                if (_sources[i] != null)
                {
                    _sources[i].transform.position += offset;
                }
            }
        }

        private AudioSource Next()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                AudioSource candidate = _sources[(_next + i) % PoolSize];
                if (!candidate.isPlaying)
                {
                    _next = (_next + i + 1) % PoolSize;
                    return candidate;
                }
            }

            AudioSource oldest = _sources[_next];
            _next = (_next + 1) % PoolSize;
            return oldest;
        }
    }
}
