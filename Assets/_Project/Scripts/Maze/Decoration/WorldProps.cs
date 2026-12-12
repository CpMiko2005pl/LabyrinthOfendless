using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Where the chamber dressing put the things gameplay may care about, in world space:
    /// crates (to hold loot) and burning fire pits (where people camp). Read-only for everyone
    /// but the dressing.
    /// <para>
    /// The lists describe the part of the world that is loaded right now. They are refilled
    /// when fragments are loaded or let go and when the origin of the world shifts, at most
    /// once a frame, and <see cref="Changed"/> fires each time. A place is listed as soon as
    /// its fragment is loaded; the prop itself appears a moment later.
    /// </para>
    /// </summary>
    public static class WorldProps
    {
        private static readonly List<Vector3> s_crates = new List<Vector3>(64);
        private static readonly List<Vector3> s_litFires = new List<Vector3>(32);

        /// <summary>Middle of the base of every crate on the ground or on another crate, metres.</summary>
        public static IReadOnlyList<Vector3> Crates => s_crates;

        /// <summary>Middle of every fire pit with a burning fire, on the ground, metres.</summary>
        public static IReadOnlyList<Vector3> LitFires => s_litFires;

        /// <summary>Seed of the world the lists describe, or null before any world was dressed.</summary>
        public static int? Seed { get; private set; }

        /// <summary>Raised after the lists were refilled.</summary>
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
