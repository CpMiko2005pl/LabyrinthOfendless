using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>
    /// Loops a long ambient clip without a seam: shortly before the end a second source starts the
    /// clip again from the top and the two cross-fade at equal power, so a click or a jump in the
    /// recording at the loop point is never heard.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CrossfadeLoop : MonoBehaviour
    {
        private readonly AudioSource[] _sources = new AudioSource[2];
        private AudioClip _clip;
        private float _crossfade;
        private int _active;
        private float _fadeElapsed = -1f;

        /// <summary>Loudness of the loop; it may change at any time.</summary>
        public float Volume { get; set; } = 1f;

        public AudioClip Clip => _clip;

        /// <summary>True while the two sources overlap.</summary>
        public bool IsCrossfading => _fadeElapsed >= 0f;

        public void Play(AudioClip clip, float crossfadeSeconds, float startSeconds)
        {
            for (int i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] == null)
                {
                    _sources[i] = gameObject.AddComponent<AudioSource>();
                    _sources[i].playOnAwake = false;
                    _sources[i].loop = false;
                    _sources[i].spatialBlend = 0f;
                    _sources[i].bypassReverbZones = true;
                }

                _sources[i].Stop();
                _sources[i].clip = clip;
            }

            _clip = clip;
            if (clip == null)
            {
                return;
            }

            _crossfade = Mathf.Min(crossfadeSeconds, clip.length * 0.25f);
            _active = 0;
            _fadeElapsed = -1f;
            AudioSource first = _sources[0];
            first.volume = Volume;
            first.time = Mathf.Clamp(startSeconds, 0f, Mathf.Max(0f, clip.length - _crossfade * 2f));
            first.Play();
        }

        private void Update()
        {
            if (_clip == null)
            {
                return;
            }

            AudioSource current = _sources[_active];
            AudioSource next = _sources[1 - _active];

            if (_fadeElapsed < 0f && (current.time >= _clip.length - _crossfade || !current.isPlaying))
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

            _fadeElapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_fadeElapsed / _crossfade);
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
