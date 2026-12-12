using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Lands
{
    /// <summary>
    /// The maze's side of every land, in one place (the sky's side is LandAtmospheres in the
    /// environment). A land without a look of its own yet uses the Overgrown Walls.
    /// </summary>
    public static class LandProfiles
    {
        /// <summary>Zarośnięte Mury: the stone, water and plants as they always were.</summary>
        public static readonly LandProfile Overgrown = new LandProfile(LandKind.OvergrownWalls);

        /// <summary>
        /// Mgliste Mokradła: standing water over about half the floor, darker, wetter and
        /// greener stone with an algae band at the foot, more moss on the tops, reeds in and
        /// beside the water and little grass.
        /// </summary>
        public static readonly LandProfile Marsh = new LandProfile(LandKind.MistyMarshes)
        {
            FloodShare = 0.64f,
            FloodNoiseScale = 34f,
            FloodDepth = 0.3f,
            WaterSurface = -0.04f,

            StoneTint = new Color(0.80f, 0.86f, 0.78f, 1f),
            MossAmount = 1.35f,
            MossTopReach = 1.6f,
            WetBase = 1.6f,
            TideHeight = 0.9f,
            TideColor = new Color(0.40f, 0.45f, 0.27f, 1f),

            MudAmount = 0.55f,
            PuddleLevel = 0.62f,
            LeavesAtWalls = 0.35f,
            SunkTint = new Color(0.62f, 0.70f, 0.46f, 1f),

            WaterDeep = new Color(0.030f, 0.036f, 0.024f, 1f),
            WaterShallow = new Color(0.085f, 0.095f, 0.055f, 1f),
            WaterAbsorption = 7f,
            WaterOpacity = 0.95f,
            WaterRipples = 0.25f,

            GrassAmount = 0.25f,
            IvyThresholdShift = 0.05f,
            ReedRate = 0.55f,
        };

        /// <summary>The profile of a land.</summary>
        public static LandProfile Of(LandKind land)
        {
            switch (land)
            {
                case LandKind.MistyMarshes:
                    return Marsh;
                // The Dead Forest has no content yet (Package J, part 2): it looks overgrown.
                default:
                    return Overgrown;
            }
        }
    }
}
