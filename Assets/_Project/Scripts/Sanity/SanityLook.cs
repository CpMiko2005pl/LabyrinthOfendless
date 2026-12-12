using UnityEngine;

namespace LabyrinthOfEndless.Sanity
{
    /// <summary>
    /// The sounds the hallucinations borrow from the game's own library: breathing recordings
    /// played muffled behind the player as whispers. Phantom steps use the footsteps of
    /// <c>Audio.AudioConfig</c>. Built by <c>Tools/Labyrinth/Sanity/Build Sanity Assets</c> into
    /// <c>Resources/Sanity/SanityLook</c>; while there is none the whispers stay silent.
    /// </summary>
    public sealed class SanityLook : ScriptableObject
    {
        /// <summary>Resources path of the asset.</summary>
        public const string ResourcePath = "Sanity/SanityLook";

        [SerializeField] private AudioClip[] _whispers = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float _whisperVolume = 0.32f;
        [SerializeField, Range(0f, 1f)] private float _stepVolume = 0.85f;

        /// <summary>Breath recordings cut into short whispers at random points.</summary>
        public AudioClip[] Whispers => _whispers;

        /// <summary>Loudness of a whisper at its peak.</summary>
        public float WhisperVolume => _whisperVolume;

        /// <summary>Phantom steps relative to an enemy's real steps.</summary>
        public float StepVolume => _stepVolume;

        /// <summary>For the asset builder.</summary>
        public void Assign(AudioClip[] whispers)
        {
            _whispers = whispers ?? new AudioClip[0];
        }
    }
}
