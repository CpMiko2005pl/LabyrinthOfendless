using System;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// The shared game as the rest of the game sees it (<c>docs/multiplayer.md</c>). Nothing
    /// outside <c>Scripts/Net</c> knows the network: game logic asks here whether this computer
    /// decides what happens, the menu asks for the service.
    /// </summary>
    public static class Coop
    {
        /// <summary>The network, or null in a build or a test without it.</summary>
        public static ICoopService Service { get; set; }

        /// <summary>
        /// Starts the local world for a seed. The menu fills it in while it is open; the network
        /// calls it when the host has started the labyrinth.
        /// </summary>
        public static Action<int> EnterWorld { get; set; }

        /// <summary>Brings the menu back when the shared game has ended under way.</summary>
        public static Action LeaveWorld { get; set; }

        /// <summary>Raised when anything the menu shows about the shared game has changed.</summary>
        public static event Action Changed;

        /// <summary>A labyrinth is being played together. False in the lobby and for one player.</summary>
        public static bool Active { get; private set; }

        /// <summary>
        /// Whether this computer decides about enemies, damage, loot and the Shift: always true
        /// for one player and for the host, false for those who joined.
        /// </summary>
        public static bool HasAuthority { get; private set; } = true;

        /// <summary>This computer's player number: 0 for the host and for one player.</summary>
        public static int LocalId { get; private set; }

        /// <summary>Called by the network when the shared game starts, ends or changes hands.</summary>
        public static void Set(bool active, bool hasAuthority, int localId = 0)
        {
            Active = active;
            HasAuthority = !active || hasAuthority;
            LocalId = active ? localId : 0;
        }

        public static void RaiseChanged() => Changed?.Invoke();

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Service = null;
            EnterWorld = null;
            LeaveWorld = null;
            Changed = null;
            Active = false;
            HasAuthority = true;
            LocalId = 0;
        }
    }
}
