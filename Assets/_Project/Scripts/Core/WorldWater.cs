using System;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// Standing water in the world, for gameplay: the basins of the cisterns hold up to about
    /// half a metre of it. The world answers through this class, so movement, footsteps and
    /// AI need no reference to the maze. While no world runs, everything is dry and flat.
    /// Both questions are cheap (no physics, no allocation) and may be asked every frame.
    /// </summary>
    public static class WorldWater
    {
        private static Func<Vector3, float> s_depthAt;
        private static Func<Vector3, float> s_groundHeightAt;

        /// <summary>
        /// Depth of the standing water at a place, in metres: from the surface down to the
        /// ground under it. 0 on dry ground. Only x and z of the position are read.
        /// </summary>
        public static float DepthAt(Vector3 worldPosition)
        {
            return s_depthAt != null ? s_depthAt(worldPosition) : 0f;
        }

        /// <summary>
        /// Height of the ground at a place, in world metres: 0 on the floor of the labyrinth,
        /// negative on the steps and the bottom of a basin. Only x and z are read.
        /// </summary>
        public static float GroundHeightAt(Vector3 worldPosition)
        {
            return s_groundHeightAt != null ? s_groundHeightAt(worldPosition) : 0f;
        }

        /// <summary>True where a character standing on the ground at this place stands in water.</summary>
        public static bool IsInWater(Vector3 worldPosition)
        {
            return DepthAt(worldPosition) > 0f;
        }

        /// <summary>The world registers itself as the source of the answers.</summary>
        public static void SetSource(Func<Vector3, float> depthAt, Func<Vector3, float> groundHeightAt)
        {
            s_depthAt = depthAt;
            s_groundHeightAt = groundHeightAt;
        }

        /// <summary>Forgets the source if it is still the given one; the world calls this when it goes away.</summary>
        public static void ClearSource(Func<Vector3, float> depthAt)
        {
            if (s_depthAt == depthAt)
            {
                s_depthAt = null;
                s_groundHeightAt = null;
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_depthAt = null;
            s_groundHeightAt = null;
        }
    }
}
