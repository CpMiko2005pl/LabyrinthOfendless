namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// How much grows and how large it is. One instance is shared by the planner and the mesh
    /// builder; treat it as read-only once vegetation is being built (a worker thread reads it).
    /// </summary>
    public sealed class VegetationSettings
    {
        // ---- Ivy ----

        /// <summary>
        /// The ivy noise (0..1, mean 0.5) has to pass this before any ivy grows; lower means
        /// more overgrown walls.
        /// </summary>
        public float IvyThreshold = 0.71f;

        /// <summary>Range of the noise above the threshold over which the ivy goes from sparse to dense.</summary>
        public float IvyRamp = 0.1f;

        /// <summary>Distance between possible vine roots along a wall, in metres.</summary>
        public float IvySlot = 0.4f;

        /// <summary>Chance of a hanging vine in a slot of a fully overgrown wall.</summary>
        public float IvyHangRate = 0.8f;

        /// <summary>Chance of a climbing vine in a slot of a fully overgrown wall.</summary>
        public float IvyClimbRate = 0.22f;

        /// <summary>Share of the hanging vines that leave the wall and hang free.</summary>
        public float IvyFreeRate = 0.16f;

        /// <summary>Longest hanging vine, in metres.</summary>
        public float IvyHangLength = 7.5f;

        /// <summary>Longest climbing vine, in metres.</summary>
        public float IvyClimbLength = 5.5f;

        /// <summary>Longest free strand, in metres.</summary>
        public float IvyFreeLength = 4.5f;

        /// <summary>A free strand never comes lower than this above the ground, in metres.</summary>
        public float IvyFreeClearance = 2.3f;

        /// <summary>Distance between two points of a vine, in metres.</summary>
        public float IvyStep = 0.15f;

        /// <summary>Leaves per point of a vine, in its sparse tail.</summary>
        public float IvyLeavesPerStep = 0.5f;

        /// <summary>Sprays of leaves per point of a vine; they give the ivy its mass.</summary>
        public float IvySpraysPerStep = 0.4f;

        /// <summary>Length of the smallest and largest spray, in metres.</summary>
        public float IvySprayMin = 0.45f;
        public float IvySprayMax = 0.8f;

        /// <summary>Share of the sprays that stand off the wall instead of lying on it.</summary>
        public float IvyStandingSprays = 0.5f;

        /// <summary>Sprays in the bush where a hanging vine roots on the wall top.</summary>
        public int IvyCrownSprays = 3;

        /// <summary>How many times more leaves a vine carries right under the wall top, where the ivy is thickest.</summary>
        public float IvyTopLeafBoost = 2f;

        /// <summary>Depth below the wall top over which that boost fades out, in metres.</summary>
        public float IvyTopDepth = 2.2f;

        /// <summary>Leaf length from petiole to tip, in metres: young and old.</summary>
        public float IvyLeafMin = 0.15f;
        public float IvyLeafMax = 0.27f;

        /// <summary>Leaves in the bush on the wall top at the root of a hanging vine, at full density.</summary>
        public int IvyCrownLeaves = 8;

        /// <summary>How far the bulge under the wall top stands off the wall, in metres.</summary>
        public float IvyBulge = 0.24f;

        /// <summary>Chance per point that a vine forks.</summary>
        public float IvyBranchChance = 0.07f;

        /// <summary>No leaf is planted once a fragment holds this many.</summary>
        public int MaxIvyLeavesPerFragment = 30000;

        // ---- Grass ----

        /// <summary>Side of the cell that can hold one tuft, in metres.</summary>
        public float GrassCell = 0.36f;

        /// <summary>Share of the cells of a garden that hold a tall tuft in the middle of a clump.</summary>
        public float GardenFill = 0.9f;

        /// <summary>Width of the strip along a wall foot in which corridor grass grows, in metres.</summary>
        public float GrassWallBand = 0.8f;

        /// <summary>No tuft stands closer to a wall than this, in metres.</summary>
        public float GrassWallMargin = 0.12f;

        /// <summary>Tallest grass of a garden, in metres.</summary>
        public float GardenGrassHeight = 1.05f;

        /// <summary>Tallest grass of a patch in another chamber, in metres.</summary>
        public float PatchGrassHeight = 0.7f;

        /// <summary>Tallest grass at a corridor wall, in metres.</summary>
        public float CorridorGrassHeight = 0.6f;

        /// <summary>Share of the cells between the clumps of a garden that hold a low tuft.</summary>
        public float GardenUndergrowth = 0.5f;

        /// <summary>How much wider a card of blades is drawn than in the atlas.</summary>
        public float GrassBladeWiden = 1.6f;

        /// <summary>No tuft is planted once the tufts of a fragment hold this many cards.</summary>
        public int MaxGrassCardsPerFragment = 24000;

        // ---- Ferns ----

        /// <summary>Side of the cell that can hold one fern, in metres.</summary>
        public float FernCell = 0.75f;

        /// <summary>Ferns stand at least this far from a wall, in metres.</summary>
        public float FernWallMargin = 0.28f;

        /// <summary>Width of the strip along a wall foot in which ferns grow, in metres.</summary>
        public float FernWallBand = 0.65f;

        /// <summary>Chance of a fern in a cell where the place is as damp and shaded as it gets.</summary>
        public float FernRate = 0.5f;

        /// <summary>Longest frond, in metres.</summary>
        public float FernSize = 0.8f;

        /// <summary>No fern is planted once a fragment holds this many.</summary>
        public int MaxFernsPerFragment = 600;

        // ---- Reeds (lands with standing water) ----

        /// <summary>Side of the cell that can hold one clump of reeds, in metres.</summary>
        public float ReedCell = 1f;

        /// <summary>Tallest clump of reeds, in metres.</summary>
        public float ReedHeight = 1.7f;

        /// <summary>Radius of the patch a clump of reeds grows from, in metres.</summary>
        public float ReedSpread = 0.3f;

        /// <summary>How much wider a reed blade is drawn than in the atlas.</summary>
        public float ReedBladeWiden = 0.8f;

        /// <summary>No clump is planted once the reeds of a fragment hold this many blades.</summary>
        public int MaxReedBladesPerFragment = 9000;

        /// <summary>The values the game uses.</summary>
        public static VegetationSettings Default { get; } = new VegetationSettings();
    }
}
