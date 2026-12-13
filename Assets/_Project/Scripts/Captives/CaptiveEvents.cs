using System;
using UnityEngine;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>
    /// What happens at the cages, for sound and anything else that wants to follow it
    /// (docs/styk.md, "Klatki Łowców"). Positions are in the scene.
    /// </summary>
    public static class CaptiveEvents
    {
        /// <summary>The player set to work on a padlock (at the lock).</summary>
        public static event Action<Vector3> LockWorkStarted;

        /// <summary>The iron grinds: on starting, then every <see cref="LockPick.NoiseInterval"/> (at the lock).</summary>
        public static event Action<Vector3> LockGrind;

        /// <summary>The player let go or walked away before the lock gave (at the lock).</summary>
        public static event Action<Vector3> LockWorkStopped;

        /// <summary>The lock gave and the door swings open (at the hinge).</summary>
        public static event Action<Vector3> CageOpened;

        /// <summary>The padlock hit the ground.</summary>
        public static event Action<Vector3> PadlockDropped;

        /// <summary>The prisoner at the bars calls to the player who comes near (at its head).</summary>
        public static event Action<Vector3> PrisonerCalled;

        /// <summary>A freed helper shouts to draw the hunters onto itself (at its head).</summary>
        public static event Action<Vector3> HelperShouted;

        /// <summary>A freed helper threw a stone: where from, where it lands.</summary>
        public static event Action<Vector3, Vector3> HelperThrewStone;

        /// <summary>A thief took something out of the player's pockets (at the player).</summary>
        public static event Action<Vector3> ItemStolen;

        /// <summary>A freed prisoner breaks into a run, away (at its feet).</summary>
        public static event Action<Vector3> PrisonerRanOff;

        public static event Action<Vector3, float> Stepped;

        internal static void RaiseStep(Vector3 at, float speed) => Stepped?.Invoke(at, speed);

        internal static void RaiseLockWorkStarted(Vector3 at) => LockWorkStarted?.Invoke(at);
        internal static void RaiseLockGrind(Vector3 at) => LockGrind?.Invoke(at);
        internal static void RaiseLockWorkStopped(Vector3 at) => LockWorkStopped?.Invoke(at);
        internal static void RaiseCageOpened(Vector3 at) => CageOpened?.Invoke(at);
        internal static void RaisePadlockDropped(Vector3 at) => PadlockDropped?.Invoke(at);
        internal static void RaisePrisonerCalled(Vector3 at) => PrisonerCalled?.Invoke(at);
        internal static void RaiseHelperShouted(Vector3 at) => HelperShouted?.Invoke(at);
        internal static void RaiseHelperThrewStone(Vector3 from, Vector3 to) => HelperThrewStone?.Invoke(from, to);
        internal static void RaiseItemStolen(Vector3 at) => ItemStolen?.Invoke(at);
        internal static void RaisePrisonerRanOff(Vector3 at) => PrisonerRanOff?.Invoke(at);

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            LockWorkStarted = null;
            LockGrind = null;
            LockWorkStopped = null;
            CageOpened = null;
            PadlockDropped = null;
            PrisonerCalled = null;
            HelperShouted = null;
            HelperThrewStone = null;
            ItemStolen = null;
            PrisonerRanOff = null;
            Stepped = null;
        }
    }
}
