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

        /// <summary>
        /// Starts the loop <paramref name="startSeconds"/> into the clip. With <paramref name="maxDistance"/>
        /// above zero it is a 3D sound placed at this object, such as a fire, fading out at that
        /// distance; otherwise it is heard everywhere alike, such as the wind.
        /// </summary>
        public void Play(AudioClip clip, float crossfadeSeconds, float startSeconds, float maxDistance = 0f)
        {
            bool positional = maxDistance > 0f;
            for (int i = 0; i < _sources.Length; i++)
            {
                if (_sources[i] == null)
                {
                    _sources[i] = gameObject.AddComponent<AudioSource>();
                    _sources[i].playOnAwake = false;
                    _sources[i].loop = false;
                    _sources[i].dopplerLevel = 0f;
                }

                AudioSource source = _sources[i];
                source.spatialBlend = positional ? 1f : 0f;
                source.bypassReverbZones = !positional;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = positional ? Mathf.Min(2f, maxDistance * 0.5f) : 1f;
                source.maxDistance = positional ? maxDistance : 500f;
                source.Stop();
                source.clip = clip;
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

        public void SetReach(float distance)
        {
            foreach (AudioSource source in _sources)
                if (source != null && !Mathf.Approximately(source.maxDistance, distance))
                    source.maxDistance = distance;
        }

        private void Update()
        {
            if (_clip == null || AudioListener.pause)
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
