using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// The lights of fire share one budget: the props give at most ten fire lights a light, two of
    /// them with shadows (<c>Maze.Decoration.Props.PropSystem</c>). Anything else that burns with a
    /// light of its own, such as a flare, reserves its slots here for as long as it burns, and the
    /// props light that many fewer fires.
    /// </summary>
    public static class FireLightBudget
    {
        /// <summary>Fire lights taken by things other than the props.</summary>
        public static int ReservedLights { get; private set; }

        /// <summary>Of those, the ones that cast shadows.</summary>
        public static int ReservedShadows { get; private set; }

        /// <summary>Takes one light, with or without shadows. Give it back with <see cref="Release"/>.</summary>
        public static void Reserve(bool shadows)
        {
            ReservedLights++;
            if (shadows)
            {
                ReservedShadows++;
            }
        }

        /// <summary>Gives back a light taken with <see cref="Reserve"/>.</summary>
        public static void Release(bool shadows)
        {
            ReservedLights = Mathf.Max(0, ReservedLights - 1);
            if (shadows)
            {
                ReservedShadows = Mathf.Max(0, ReservedShadows - 1);
            }
        }

        /// <summary>How many of <paramref name="total"/> slots are left for the props, never below zero.</summary>
        public static int Left(int total, int reserved)
        {
            return Mathf.Max(0, total - reserved);
        }

        /// <summary>Forgets every reservation, between Play sessions and in tests.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            ReservedLights = 0;
            ReservedShadows = 0;
        }
    }
}
