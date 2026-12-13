using UnityEngine;

namespace LabyrinthOfEndless.Audio
{
    /// <summary>Reference to the existing calm air recording, separate from the gusting wind.</summary>
    public sealed class StillAir : ScriptableObject
    {
        [SerializeField] private AudioClip _loop;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.04f;

        public AudioClip Loop => _loop;
        public float Volume => _volume;
    }
}
