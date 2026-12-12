using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Where the chamber dressing put the things gameplay may care about, in world space:
    /// crates (to hold loot) and burning fire pits (where people camp). Read-only for everyone
    /// but the dressing.
    /// <para>
    /// The lists are filled as soon as the dressing is planned, which happens while the world
    /// builds its first fragment, so they are complete by the time <c>WorldEvents</c> announces
    /// the world; the props themselves appear a moment later. A new world clears and refills
    /// them, and <see cref="Changed"/> fires each time.
    /// </para>
    /// </summary>
    public static class WorldProps
    {
        private static readonly List<Vector3> s_crates = new List<Vector3>(32);
        private static readonly List<Vector3> s_litFires = new List<Vector3>(16);

        /// <summary>Middle of the base of every crate on the ground or on another crate, metres.</summary>
        public static IReadOnlyList<Vector3> Crates => s_crates;

        /// <summary>Middle of every fire pit with a burning fire, on the ground, metres.</summary>
        public static IReadOnlyList<Vector3> LitFires => s_litFires;

        /// <summary>Seed of the world the lists describe, or null before any world was dressed.</summary>
        public static int? Seed { get; private set; }

        /// <summary>Raised after the lists were refilled for a new world.</summary>
        public static event System.Action Changed;

        internal static void Set(int seed, List<Vector3> crates, List<Vector3> litFires)
        {
            s_crates.Clear();
            s_crates.AddRange(crates);
            s_litFires.Clear();
            s_litFires.AddRange(litFires);
            Seed = seed;
            Changed?.Invoke();
        }

        internal static void Clear()
        {
            s_crates.Clear();
            s_litFires.Clear();
            Seed = null;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Clear();
            Changed = null;
        }
    }
}
