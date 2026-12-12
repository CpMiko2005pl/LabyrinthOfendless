using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// A long recording looped without a seam: shortly before the end a second source starts
    /// the clip again and the two cross-fade at equal power. Heard everywhere alike (2D), so it
    /// suits rain, which falls all around. Ticked by its owner; stops itself while silent.
    /// </summary>
    internal sealed class WeatherLoop
    {
        private readonly AudioSource[] _sources = new AudioSource[2];
        private readonly AudioLowPassFilter[] _filters = new AudioLowPassFilter[2];
        private readonly AudioClip _clip;
        private readonly float _crossfade;
        private int _active;
        private float _fadeElapsed = -1f;
        private WeatherRandom _random;

        /// <summary>
        /// Makes the loop under <paramref name="parent"/>: each of its two sources sits on an
        /// object of its own with its own low-pass filter, so <see cref="Cutoff"/> reaches both.
        /// </summary>
        public WeatherLoop(Transform parent, string name, AudioClip clip, float crossfadeSeconds, uint seed)
        {
            _clip = clip;
            _random = new WeatherRandom(seed);
            _crossfade = clip != null ? Mathf.Min(crossfadeSeconds, clip.length * 0.25f) : 0f;
            for (int i = 0; i < _sources.Length; i++)
            {
                var voice = new GameObject(name + i);
                voice.transform.SetParent(parent, false);
                AudioSource source = voice.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                source.bypassReverbZones = true;
                source.clip = clip;
                source.volume = 0f;
                _sources[i] = source;
                if (clip != null)
                {
                    _filters[i] = voice.AddComponent<AudioLowPassFilter>();
                    _filters[i].cutoffFrequency = 22000f;
                }
            }
        }

        /// <summary>Loudness the loop is heading for; 0 stops it.</summary>
        public float Volume { get; set; }

        /// <summary>Low-pass cutoff of both sources, Hz; 22000 leaves the sound as recorded.</summary>
        public float Cutoff
        {
            set
            {
                for (int i = 0; i < _filters.Length; i++)
                {
                    if (_filters[i] != null)
                    {
                        _filters[i].cutoffFrequency = value;
                    }
                }
            }
        }

        /// <summary>True while a source plays.</summary>
        public bool IsPlaying => _sources[_active].isPlaying;

        public void Tick(float deltaTime)
        {
            if (_clip == null)
            {
                return;
            }

            AudioSource current = _sources[_active];
            AudioSource next = _sources[1 - _active];

            if (Volume <= 0.0005f)
            {
                if (current.isPlaying || next.isPlaying)
                {
                    current.Stop();
                    next.Stop();
                    _fadeElapsed = -1f;
                }

                return;
            }

            if (!current.isPlaying && _fadeElapsed < 0f)
            {
                // Start somewhere in the recording, so a new shower never opens the same way.
                current.time = _random.Range(0f, Mathf.Max(0f, _clip.length - _crossfade * 3f));
                current.volume = Volume;
                current.Play();
            }

            if (_fadeElapsed < 0f && current.time >= _clip.length - _crossfade)
            {
                next.time = 0f;
                next.volume = 0f;
                next.Play();
                _fadeElapsed = 0f;
            }

            if (_fadeElapsed < 0f)
            {
                current.volume = Volume;
                return;
            }

            _fadeElapsed += deltaTime;
            float t = Mathf.Clamp01(_fadeElapsed / Mathf.Max(_crossfade, 0.01f));
            current.volume = Volume * Mathf.Cos(t * Mathf.PI * 0.5f);
            next.volume = Volume * Mathf.Sin(t * Mathf.PI * 0.5f);
            if (t >= 1f)
            {
                current.Stop();
                _active = 1 - _active;
                _fadeElapsed = -1f;
            }
        }
    }
}
