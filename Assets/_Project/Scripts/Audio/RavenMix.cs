using LabyrinthOfEndless.Wildlife;
using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>Flocks from neighbouring regions can still be within earshot across the border.</summary>
    internal sealed class RavenMix
    {
        private RavenField _field;
        private AudioSource[] _voices;
        private readonly float[] _original = new float[RavenVoice.PoolSize];
        private readonly float[] _applied = new float[RavenVoice.PoolSize];

        public void Apply(float gain)
        {
            if (gain >= 1f && _voices == null) return;
            RavenField field = RavenField.Active;
            if (field == null) return;
            if (_field != field || _voices == null)
            {
                _field = field;
                _voices = field.GetComponentsInChildren<AudioSource>();
                for (int i = 0; i < Mathf.Min(_voices.Length, _original.Length); i++)
                    _original[i] = _voices[i].volume;
            }

            // RavenVoice assigns a fresh volume whenever it reuses a pooled source.
            for (int i = 0; i < Mathf.Min(_voices.Length, _original.Length); i++)
            {
                AudioSource voice = _voices[i];
                if (voice.volume != _applied[i]) _original[i] = voice.volume;
                voice.volume = _applied[i] = _original[i] * gain;
            }
            if (gain >= 1f) _voices = null;
        }
    }
}
