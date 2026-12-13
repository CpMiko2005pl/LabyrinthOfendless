using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>The prepared footstep sounds for every surface, picked so the same one never plays twice in a row.</summary>
    public sealed class FootstepBank
    {
        private const float MaxStepSeconds = 0.6f;

        private readonly AudioConfig _config;
        private readonly AudioClip[][] _steps;
        private readonly int[] _last;

        public FootstepBank(AudioConfig config)
        {
            _config = config;
            int surfaces = System.Enum.GetValues(typeof(GroundSurface)).Length;
            _steps = new AudioClip[surfaces][];
            _last = new int[surfaces];
            for (int i = 0; i < surfaces; i++)
            {
                var surface = (GroundSurface)i;
                AudioClip[] clips = config.Steps(surface);
                _steps[i] = surface == GroundSurface.Water || surface == GroundSurface.Ash || surface == GroundSurface.Deck
                    ? clips : PreparedClips.Prepare(clips, false, MaxStepSeconds);
                _last[i] = -1;
            }
        }

        public int Count(GroundSurface surface) => _steps[(int)surface].Length;

        /// <summary>A step on <paramref name="surface"/>, or on stone if that surface has none. Null when there are no steps at all.</summary>
        public AudioClip Pick(GroundSurface surface)
        {
            int index = (int)surface;
            if (_steps[index].Length == 0)
            {
                index = (int)GroundSurface.Stone;
            }

            AudioClip[] clips = _steps[index];
            if (clips.Length == 0)
            {
                return null;
            }

            int pick = Random.Range(0, clips.Length);
            if (clips.Length > 1 && pick == _last[index])
            {
                pick = (pick + 1 + Random.Range(0, clips.Length - 1)) % clips.Length;
            }

            _last[index] = pick;
            return clips[pick];
        }

        public float Volume(GroundSurface surface) => _config.StepVolume(surface);
    }
}
