using System;
using UnityEngine;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>
    /// What the catwalks do, for sound (docs/styk.md, "Kładki Łowców"). Positions are in the scene.
    /// Nothing here changes the game.
    /// </summary>
    public static class CatwalkEvents
    {
        /// <summary>A hunter sets foot on a ladder: where, and whether it goes up.</summary>
        public static event Action<Vector3, bool> LadderStarted;

        /// <summary>A rung under a climbing hunter, about every 0.6 m of height.</summary>
        public static event Action<Vector3> LadderRung;

        /// <summary>A hunter steps off a ladder: on the deck (true) or on the floor.</summary>
        public static event Action<Vector3, bool> LadderFinished;

        /// <summary>A lookout on a catwalk has seen the player and calls the hunters round: where it stands.</summary>
        public static event Action<Vector3> LookoutCalled;

        public static event System.Action<Vector3> BoardCreak;

        internal static bool Warn(Vector3 position)
        {
            if (BoardCreak == null) return false;
            BoardCreak(position);
            return true;
        }

        internal static void RaiseLadderStarted(Vector3 at, bool up) => LadderStarted?.Invoke(at, up);

        internal static void RaiseLadderRung(Vector3 at) => LadderRung?.Invoke(at);

        internal static void RaiseLadderFinished(Vector3 at, bool onDeck) => LadderFinished?.Invoke(at, onDeck);

        internal static void RaiseLookoutCalled(Vector3 at) => LookoutCalled?.Invoke(at);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            BoardCreak = null;
            LadderStarted = null;
            LadderRung = null;
            LadderFinished = null;
            LookoutCalled = null;
        }
    }
}
