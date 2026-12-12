using System;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// What the floor is covered with at a place in the world: leaf litter in the Dead Forest,
    /// water where <see cref="WorldWater"/> has some, the stone floor elsewhere. For footsteps
    /// and for how loud a step is. Reads only x and z, allocates nothing and is cheap enough to
    /// ask every step (or every frame). The world supplies the answer once it runs; before
    /// that, and outside every loaded region, it is <see cref="GroundCover.Paving"/> (or water).
    /// </summary>
    public static class WorldGround
    {
        private static Func<Vector3, GroundCover> s_coverAt;

        /// <summary>The cover of the floor at a scene position.</summary>
        public static GroundCover CoverAt(Vector3 worldPosition)
        {
            if (WorldWater.IsInWater(worldPosition))
            {
                return GroundCover.Water;
            }

            return s_coverAt != null ? s_coverAt(worldPosition) : GroundCover.Paving;
        }

        /// <summary>True where the floor is thick with dry leaves (every step rustles).</summary>
        public static bool IsLeafLitter(Vector3 worldPosition)
        {
            return CoverAt(worldPosition) == GroundCover.LeafLitter;
        }

        /// <summary>True where the floor is a carpet of ash (steps are muffled, prints stay).</summary>
        public static bool IsAsh(Vector3 worldPosition)
        {
            return CoverAt(worldPosition) == GroundCover.Ash;
        }

        /// <summary>Called by the world: where the answer comes from. Pass the same delegate to <see cref="ClearSource"/>.</summary>
        public static void SetSource(Func<Vector3, GroundCover> coverAt)
        {
            s_coverAt = coverAt;
        }

        public static void ClearSource(Func<Vector3, GroundCover> coverAt)
        {
            if (s_coverAt == coverAt)
            {
                s_coverAt = null;
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_coverAt = null;
        }
    }
}
