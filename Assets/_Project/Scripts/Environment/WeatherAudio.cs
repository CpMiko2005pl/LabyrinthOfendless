using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// The sound of the weather: two loops of rain whose mix follows the strength of the rain,
    /// muffled under a roof, and thunder. A strike is heard Distance / 343 s after its flash,
    /// quieter and duller the further away it was (a low-pass filter takes the crack away),
    /// panned toward where it flashed. Rain and thunder are heard everywhere alike; the wind is
    /// the ambience's (Scripts/Audio), which follows <c>WorldWind</c>.
    /// </summary>
    internal sealed class WeatherAudio : System.IDisposable
    {
        private const int ThunderVoices = 3;

        // Mix levels: rain sits under the footsteps, thunder may drown everything.
        private const float RainLevel = 0.55f;
        private const float ThunderLevel = 1f;

        private readonly GameObject _host;
        private readonly WeatherLoop _light;
        private readonly WeatherLoop _heavy;
        private readonly AudioSource[] _thunder = new AudioSource[ThunderVoices];
        private readonly AudioLowPassFilter[] _thunderFilters = new AudioLowPassFilter[ThunderVoices];
        private readonly float[] _thunderVolume = new float[ThunderVoices];
        private readonly AudioClip[] _close;
        private readonly AudioClip[] _far;
        private int _nextVoice;
        private float _shelter;

        public WeatherAudio(Transform parent, WeatherResources resources)
        {
            _host = new GameObject("WeatherAudio");
            _host.transform.SetParent(parent, false);

            _light = new WeatherLoop(_host.transform, "RainLight", resources.RainLight, 4f, 11u);
            _heavy = new WeatherLoop(_host.transform, "RainHeavy", resources.RainHeavy, 4f, 23u);

            _close = resources.ThunderClose ?? new AudioClip[0];
            _far = resources.ThunderFar ?? new AudioClip[0];
            AudioClip anyThunder = _close.Length > 0 ? _close[0] : (_far.Length > 0 ? _far[0] : null);
            if (anyThunder == null)
            {
                return;
            }

            for (int i = 0; i < ThunderVoices; i++)
            {
                var voice = new GameObject("Thunder" + i);
                voice.transform.SetParent(_host.transform, false);
                AudioSource source = voice.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                source.bypassReverbZones = true;
                // A filter wants a clip on its source, or Unity complains every frame.
                source.clip = anyThunder;
                _thunder[i] = source;
                _thunderFilters[i] = voice.AddComponent<AudioLowPassFilter>();
            }
        }

        /// <summary>How loud the thunder is right now, 0..1, for gameplay (a roll drowns a shot).</summary>
        public float ThunderLoudness { get; private set; }

        /// <summary>
        /// Mixes the rain for its strength (0..1) and how far the listener is under a roof
        /// (<paramref name="shelter"/>, 0 open sky .. 1 indoors), and follows the thunder.
        /// </summary>
        public void Tick(float deltaTime, float rain, float shelter)
        {
            _shelter = Mathf.MoveTowards(_shelter, Mathf.Clamp01(shelter), deltaTime * 2.5f);

            // Drizzle is the light loop alone; from steady rain on the heavy loop takes over.
            float light = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.02f, 0.3f, rain)) * (1f - 0.65f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, rain)));
            float heavy = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, rain));
            float roof = 1f - 0.45f * _shelter;
            _light.Volume = light * RainLevel * roof * LabyrinthOfEndless.Core.AmbienceMix.Gain;
            _heavy.Volume = heavy * RainLevel * roof * LabyrinthOfEndless.Core.AmbienceMix.Gain;
            float cutoff = Mathf.Lerp(22000f, 900f, _shelter);
            _light.Cutoff = cutoff;
            _heavy.Cutoff = cutoff;
            _light.Tick(deltaTime);
            _heavy.Tick(deltaTime);

            float loudness = 0f;
            for (int i = 0; i < ThunderVoices; i++)
            {
                AudioSource source = _thunder[i];
                if (source == null || !source.isPlaying || source.clip == null)
                {
                    continue;
                }

                // The roll is loudest early and dies away over the clip.
                float left = 1f - Mathf.Clamp01(source.time / source.clip.length);
                loudness = Mathf.Max(loudness, _thunderVolume[i] * left * left);
            }

            ThunderLoudness = loudness;
        }

        /// <summary>Plays the thunder of a strike now. <paramref name="pan"/> is -1 left .. 1 right of the listener.</summary>
        public void PlayThunder(float distance, float pan, float roll)
        {
            bool close = distance < LightningModel.CloseDistance;
            AudioClip[] set = close && _close.Length > 0 ? _close : (_far.Length > 0 ? _far : _close);
            if (set.Length == 0 || _thunder[0] == null)
            {
                return;
            }

            AudioClip clip = set[Mathf.Min(set.Length - 1, (int)(roll * set.Length))];
            if (clip == null)
            {
                return;
            }

            int voice = _nextVoice;
            _nextVoice = (_nextVoice + 1) % ThunderVoices;
            AudioSource source = _thunder[voice];
            float volume = LightningModel.ThunderVolume(distance) * ThunderLevel;
            source.Stop();
            source.clip = clip;
            source.volume = volume * (1f - 0.35f * _shelter);
            source.panStereo = Mathf.Clamp(pan, -1f, 1f) * 0.6f;
            // Far thunder rolls slower and lower.
            source.pitch = Mathf.Lerp(1.04f, 0.86f, Mathf.InverseLerp(300f, 5000f, distance)) * Mathf.Lerp(0.97f, 1.03f, roll);
            _thunderFilters[voice].cutoffFrequency = Mathf.Min(LightningModel.ThunderCutoff(distance), Mathf.Lerp(22000f, 2500f, _shelter));
            _thunderVolume[voice] = volume;
            source.Play();
        }

        public void Dispose()
        {
            if (_host != null)
            {
                WeatherResources.Release(_host);
            }
        }
    }
}
