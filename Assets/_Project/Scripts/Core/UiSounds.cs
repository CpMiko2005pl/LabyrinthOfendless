using System;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>The menu moments that have a sound.</summary>
    public enum UiSound
    {
        Hover,
        Click,
        PauseOpen,
        PauseClose,
        Death,
        NewAttempt,
    }

    /// <summary>
    /// The menus say which sound belongs to the moment and the audio code plays it. The menus
    /// cannot reference the audio assembly themselves: audio already depends, through the
    /// sketchbook and the save, on the menus.
    /// </summary>
    public static class UiSounds
    {
        public static event Action<UiSound> Played;

        public static void Play(UiSound sound)
        {
            Played?.Invoke(sound);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Played = null;
        }
    }
}
