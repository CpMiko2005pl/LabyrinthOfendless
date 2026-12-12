using System;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// What the Cultists do, for sound and anything else that wants to follow them. Positions are
    /// in the scene at the moment of the event. Chanting can also follow
    /// <see cref="CultistProcession.All"/> (each procession's leader and whether it holds a ritual).
    /// </summary>
    public static class CultistEvents
    {
        /// <summary>A procession has formed in the loaded area (out of the player's sight): where its leader stands.</summary>
        public static event Action<CultistProcession> ProcessionStarted;

        /// <summary>A procession stopped in a circle for a ritual: the centre of the circle.</summary>
        public static event Action<CultistProcession, Vector3> RitualStarted;

        /// <summary>The ritual is over and the procession walks on.</summary>
        public static event Action<CultistProcession, Vector3> RitualEnded;

        /// <summary>Two or three broke formation after the player or another faction: where the threat was.</summary>
        public static event Action<CultistProcession, Vector3> Roused;

        /// <summary>The screen went dark: the player was taken where the first position says and wakes at the second.</summary>
        public static event Action<Vector3, Vector3> PlayerTaken;

        /// <summary>The player opens their eyes at the wake place (the screen starts to clear).</summary>
        public static event Action<Vector3> PlayerWoke;

        internal static void RaiseProcessionStarted(CultistProcession procession) => ProcessionStarted?.Invoke(procession);

        internal static void RaiseRitualStarted(CultistProcession procession, Vector3 centre) => RitualStarted?.Invoke(procession, centre);

        internal static void RaiseRitualEnded(CultistProcession procession, Vector3 centre) => RitualEnded?.Invoke(procession, centre);

        internal static void RaiseRoused(CultistProcession procession, Vector3 threat) => Roused?.Invoke(procession, threat);

        internal static void RaisePlayerTaken(Vector3 takenAt, Vector3 wakeAt) => PlayerTaken?.Invoke(takenAt, wakeAt);

        internal static void RaisePlayerWoke(Vector3 wakeAt) => PlayerWoke?.Invoke(wakeAt);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ProcessionStarted = null;
            RitualStarted = null;
            RitualEnded = null;
            Roused = null;
            PlayerTaken = null;
            PlayerWoke = null;
        }
    }
}
