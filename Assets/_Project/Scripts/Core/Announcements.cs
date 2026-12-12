using System;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// Short messages that fade in over the game and out again without stopping it, in the
    /// style of the pause screen: the name of a land, "Brama się zatrzasnęła", the first dusk.
    /// Anyone may post; the UI shows them one after another. The UI announces a change of
    /// land and the first dusk of a run by itself.
    /// </summary>
    public static class Announcements
    {
        private static Action<Announcement> s_posted;

        /// <summary>Raised for every message posted, on the thread that posted it (the main thread).</summary>
        public static event Action<Announcement> Posted
        {
            add => s_posted += value;
            remove => s_posted -= value;
        }

        /// <summary>
        /// Shows <paramref name="title"/> (a few words, Polish), with an optional small line
        /// above it (<paramref name="kicker"/>) and one below (<paramref name="subtitle"/>).
        /// </summary>
        public static void Post(string title, string subtitle = null, string kicker = null)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return;
            }

            s_posted?.Invoke(new Announcement(kicker, title, subtitle));
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_posted = null;
        }
    }

    /// <summary>One message for <see cref="Announcements"/>.</summary>
    public readonly struct Announcement
    {
        public Announcement(string kicker, string title, string subtitle)
        {
            Kicker = kicker;
            Title = title;
            Subtitle = subtitle;
        }

        /// <summary>The small line above the title, or null.</summary>
        public string Kicker { get; }

        public string Title { get; }

        /// <summary>The line under the title, or null.</summary>
        public string Subtitle { get; }
    }
}
