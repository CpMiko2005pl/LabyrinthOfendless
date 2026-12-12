using System;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// How the props start their looping sounds (fire, dripping water). The Maze assembly
    /// cannot reference the Audio assembly (Audio references Maze), so the bridge in
    /// Scripts/Maze/Sound installs <see cref="LoopStarter"/>, which plays the loop through the
    /// game's seamless <c>CrossfadeLoop</c>. Without it a plain looping AudioSource is used.
    /// </summary>
    public static class PropSounds
    {
        /// <summary>
        /// Starts a positional loop on a host object: (host, clip, crossfade seconds, start
        /// seconds, distance at which it is no longer heard, volume).
        /// </summary>
        public static Action<GameObject, AudioClip, float, float, float, float> LoopStarter { get; set; }

        internal static void StartLoop(GameObject host, AudioClip clip, float crossfadeSeconds, float startSeconds, float maxDistance, float volume)
        {
            if (host == null || clip == null)
            {
                return;
            }

            if (LoopStarter != null)
            {
                LoopStarter(host, clip, crossfadeSeconds, startSeconds, maxDistance, volume);
                return;
            }

            AudioSource source = host.GetComponent<AudioSource>();
            if (source == null)
            {
                source = host.AddComponent<AudioSource>();
            }

            source.clip = clip;
            source.loop = true;
            source.playOnAwake = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = Mathf.Min(2f, maxDistance * 0.5f);
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            source.volume = volume;
            source.Play();
        }
    }
}
