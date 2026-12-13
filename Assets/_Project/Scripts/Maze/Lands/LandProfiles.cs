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
            IslandChance = 0.09f,
            ChamberReeds = 2.4f,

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
            ShoreStones = 0.85f,
            WaterLineBand = 0.14f,
            SoilEdge = 0.9f,

            // Colours are gamma values (as in the Inspector); the shader gets them linear.
            // Murky green-brown below a hand's depth, the bottom showing through the first
            // centimetres. The sky in it is kept a little dull (in the fog a bright one turns
            // the water the colour of the air); near the walls they darken it.
            WaterDeep = new Color(0.20f, 0.20f, 0.12f, 1f),
            WaterShallow = new Color(0.30f, 0.28f, 0.17f, 1f),
            WaterAbsorption = 11f,
            WaterOpacity = 0.96f,
            WaterRipples = 0.32f,
            WaterRippleTile = 1.7f,
            WaterReflection = 0.9f,
            WaterGlint = 2.5f,
            WaterSkyOcclusion = 0.2f,
            WaterWallColor = new Color(0.30f, 0.32f, 0.26f, 1f),
            WaterShoreLine = 0.9f,
            WaterDuckweed = 1f,
            WaterLeaves = 0.8f,

            GrassAmount = 0.25f,
            IvyThresholdShift = 0.05f,
            ReedRate = 0.85f,
        };

        /// <summary>
        /// Martwy Las: dry, pale grey-brown stone with dead brown moss and pale lichen, a thick
        /// carpet of dry leaves drifted against the walls, few puddles, bare woody vines, straw
        /// grass and dead ferns; dead trees, fallen trunks and roots that burst the walls
        /// (<see cref="ForestDressing"/>), more places for the Lost to hide and more great trees
        /// on the skyline.
        /// </summary>
        public static readonly LandProfile DeadForest = new LandProfile(LandKind.DeadForest)
        {
            // Dry, pale warm grey: the scans' own olive cast taken out (saturation 0, the warmth
            // comes from the tint alone), the film before the moss only a faint dusty darkening
            // and the moss almost gone, so no green is left on the stone.
            StoneTint = new Color(1.42f, 1.3f, 1.14f, 1f),
            StoneSaturation = 0f,
            StainColor = new Color(0.93f, 0.9f, 0.86f, 1f),
            MossAmount = 0.08f,
            MossTopReach = 0.45f,
            WetBase = 0.45f,
            MossColor = new Color(0.40f, 0.33f, 0.25f, 1f),
            LichenColor = new Color(0.74f, 0.70f, 0.64f, 1f),
            LichenAmount = 0.9f,
            MossSaturation = 0f,
            StreakAmount = 0.65f,

            UsesDryGround = true,
            MudAmount = 0.08f,
            PuddleLevel = 0.12f,
            LeavesAtWalls = 1f,
            LeavesScatter = 0.45f,
            LeavesCover = 0.55f,
            DirtAmount = 0.42f,
            LeavesColor = new Color(0.34f, 0.27f, 0.19f, 1f),
            LeavesSaturation = 0.42f,
            DirtColor = new Color(0.34f, 0.29f, 0.23f, 1f),
            JointMoss = 0.12f,
            SoilMoss = 0.1f,
            SoilEdge = 0.9f,
            LitterDrift = 0.2f,
            Underfoot = GroundCover.LeafLitter,

            GrassAmount = 0.45f,
            FernAmount = 0.6f,
            IvyThresholdShift = -0.12f,
            IvyLeafShare = 0.1f,
            IvyStemScale = 2.3f,
            FoliageDryness = 0.92f,
            FoliageDryColor = new Color(0.56f, 0.43f, 0.26f, 1f),

            Forest = new ForestDressing(),
            EnemySpotScale = 1.6f,
            GreatTreeScale = 2.6f,
        };

        public static readonly LandProfile HunterQuarter = new LandProfile(LandKind.HunterQuarter)
        {
            StoneTint = new Color(.93f, .9f, .86f),
            StoneSaturation = .06f,
            StainColor = new Color(.43f, .39f, .34f, .18f),
            MossAmount = .025f,
            WetBase = .12f,
            LichenAmount = .12f,
            StreakAmount = .84f,
            UsesDryGround = true,
            DirtAmount = .88f,
            DirtColor = new Color(.32f, .27f, .21f),
            LeavesAtWalls = 0f,
            LeavesScatter = 0f,
            LeavesCover = 0f,
            MudAmount = .06f,
            PuddleLevel = .06f,
            JointMoss = .05f,
            SoilMoss = .02f,
            GrassAmount = .08f,
            FernAmount = .04f,
            IvyThresholdShift = .36f,
            IvyLeafShare = .05f,
            FoliageDryness = .86f,
            EnemySpotScale = 1.45f,
            GreatTreeScale = .12f,
        };

        /// <summary>
        /// Popielisko (docs/krainy/popielisko.md §2): soot-dark, warm-grey stone almost without
        /// colour, soot tongues and heat-bleached patches on the walls, and a carpet of
        /// grey-white ash over charred earth. The ash cover plays on the ground shader's
        /// leaf fields over the ash ground material (a fine powder scan in the leaves
        /// slot, drifted against the walls by <see cref="LandProfile.LitterDrift"/>);
        /// there is no separate _AshCover. Underfoot it is its own cover,
        /// <see cref="GroundCover.Ash"/>. The burnt props come from the ashen dressing in
        /// ChamberDresser, so <see cref="LandProfile.Forest"/> stays null.
        /// </summary>
        public static readonly LandProfile Popielisko = new LandProfile(LandKind.Popielisko)
        {
            FloodShare = 0f,
            IslandChance = 0f,
            ChamberReeds = 0f,

            StoneTint = new Color(0.62f, 0.58f, 0.54f, 1f),
            StoneSaturation = 0.05f,
            StainColor = new Color(0.22f, 0.20f, 0.19f, 1f),
            MossAmount = 0.02f,
            MossTopReach = 0.30f,
            WetBase = 0.25f,
            TideHeight = 0f,
            TideColor = new Color(0.30f, 0.28f, 0.25f, 1f),
            MossColor = new Color(0.18f, 0.17f, 0.16f, 1f),
            // The sheet's grey (0.68, 0.66, 0.62) read yellow-green in game: the wall shader
            // tints lichen toward (0.95, 1, 0.84), so the colour is pre-compensated and the
            // crusts land back on ash grey (muse10, day screenshot; sheet §2 note).
            LichenColor = new Color(0.72f, 0.66f, 0.74f, 1f),
            LichenAmount = 0.35f,
            MossSaturation = 0f,
            StreakAmount = 1.25f,
            // Fire read on the stone itself (second look pass): soot tongues rising
            // from the ground, a blackened foot, pale cracked heat-bleached patches.
            SootAmount = 1.1f,
            SootColor = new Color(0.030f, 0.027f, 0.025f, 1f),
            SootBleachColor = new Color(0.58f, 0.55f, 0.51f, 1f),

            UsesDryGround = true,
            // The ash ground material (grey-white ash powder over charred earth)
            // replaces the dry leaf litter the ash played on before; the dry
            // ground stays the fallback while that material is missing.
            UsesAshGround = true,
            MudAmount = 0.04f,
            PuddleLevel = 0.05f,
            LeavesAtWalls = 1f,
            LeavesScatter = 0.55f,
            LeavesCover = 0.85f,
            LeavesColor = new Color(0.64f, 0.62f, 0.59f, 1f),
            LeavesSaturation = 0.03f,
            DirtAmount = 0.50f,
            DirtColor = new Color(0.20f, 0.18f, 0.16f, 1f),
            JointMoss = 0.02f,
            SoilMoss = 0.02f,
            SoilEdge = 0.85f,
            LitterDrift = 0.22f,
            Underfoot = GroundCover.Ash,
            SunkTint = new Color(0.40f, 0.38f, 0.35f, 1f),
            ShoreStones = 0f,

            // Everything here burnt: no grass, no ferns, no ivy leaves at all -
            // only the bare charred ivy stems stay (second look pass).
            GrassAmount = 0f,
            IvyThresholdShift = 0.55f,
            ReedRate = 0f,
            FernAmount = 0f,
            IvyLeafShare = 0f,
            IvyStemScale = 1.6f,
            FoliageDryness = 1f,
            FoliageDryColor = new Color(0.16f, 0.15f, 0.14f, 1f),

            EnemySpotScale = 1.15f,
            GreatTreeScale = 0.30f,
        };

        /// <summary>
        /// Blade Mury (docs/krainy/blade_mury.md §2): bleached white stone without its own
        /// colour, almost no moss, pale lichen crusts and bone dust between the paving slabs.
        /// No standing water, no trees and no forest dressing; the ossuary props come from
        /// the pale dressing in ChamberDresser, so <see cref="LandProfile.Forest"/> stays null.
        /// Underfoot it stays paving; the quiet chalk step belongs to the sound layer.
        /// </summary>
        public static readonly LandProfile BladeMury = new LandProfile(LandKind.BladeMury)
        {
            FloodShare = 0f,
            IslandChance = 0f,

            // Second look (muse27): on muse17's (1.12, 1.09, 1.08) the day walls
            // read the same mid-grey as every other land (coordinator, v2 shots),
            // because the product with the clean base (0.47, 0.49, 0.51) is only
            // about 0.53 and the scan's dark mottling scales with it. Bleached
            // limestone needs the product near (0.82, 0.80, 0.75): the faces go
            // chalky while the scan's own joints stay the darker grey the sheet
            // asks for, and the warm channel order keeps it chalk, not blue ice.
            // Moss is now exactly 0, so no dark moss film can stain the stone.
            StoneTint = new Color(1.75f, 1.63f, 1.47f, 1f),
            StoneSaturation = 0f,
            StainColor = new Color(0.96f, 0.95f, 0.92f, 1f),
            MossAmount = 0f,
            MossTopReach = 0.25f,
            WetBase = 0.15f,
            TideHeight = 0f,
            MossColor = new Color(0.45f, 0.44f, 0.40f, 1f),
            // The sheet's pale crust (0.82, 0.81, 0.76) read olive in game: the wall
            // shader tints lichen toward (0.95, 1, 0.84) by a varying macro factor,
            // so the colour is half-compensated against it, muse10's Popielisko way
            // (full compensation read lavender where the factor is low; sheet §2).
            LichenColor = new Color(0.84f, 0.81f, 0.83f, 1f),
            LichenAmount = 0.45f,
            MossSaturation = 0f,
            // Grey water streaks stay (sheet §2 asks for them on the chalk).
            StreakAmount = 0.55f,

            UsesDryGround = false,
            MudAmount = 0.04f,
            PuddleLevel = 0.05f,
            LeavesAtWalls = 0f,
            LeavesScatter = 0f,
            LeavesCover = 0f,
            DirtAmount = 0.70f,
            DirtColor = new Color(0.76f, 0.74f, 0.68f, 1f),
            JointMoss = 0f,
            SoilMoss = 0f,
            SoilEdge = 0.7f,
            LitterDrift = 0.05f,
            Underfoot = GroundCover.Paving,
            ShoreStones = 0f,

            GrassAmount = 0.06f,
            IvyThresholdShift = 0.55f,
            ReedRate = 0f,
            FernAmount = 0f,
            IvyLeafShare = 0.05f,
            IvyStemScale = 1.2f,
            FoliageDryness = 0.85f,
            FoliageDryColor = new Color(0.68f, 0.66f, 0.60f, 1f),

            EnemySpotScale = 0.5f,
            GreatTreeScale = 0f,
        };

        /// <summary>
        /// Głębia (docs/krainy/glebia.md §2): black, wet, almost colourless stone with a
        /// cold film instead of greenery, frequent black puddles in the paving and nothing
        /// growing at all. The glowing veins ride on the vein fields below (sheet §1); the
        /// black props come from the deep dressing in ChamberDresser, so
        /// <see cref="LandProfile.Forest"/> stays null. All threats at once: the enemy
        /// spots scale up.
        /// </summary>
        public static readonly LandProfile Glebia = new LandProfile(LandKind.Glebia)
        {
            FloodShare = 0f,
            IslandChance = 0f,

            // The sheet's (0.20, 0.23, 0.29) multiplied the wall scan's base colour
            // (about 0.47) down to near black and the day read as night in game
            // (muse13, day screenshot; the same trap muse11 hit on Blade Mury), so
            // the tint is lifted until the day reads as a dim, wrong day (sheet §2).
            // The second look (muse26): muse13's lift (0.42, 0.48, 0.60) under the
            // land's blue light read as flat saturated blue paint, not stone: the
            // tint is now almost neutral, only a breath colder than grey, and a
            // little brighter, so the day wall is black wet stone under a cold
            // light (look_glebia_day_v2 judged by the coordinator).
            StoneTint = new Color(0.50f, 0.53f, 0.57f, 1f),
            StoneSaturation = 0.05f,
            StainColor = new Color(0.07f, 0.10f, 0.14f, 1f),
            MossAmount = 0f,
            MossTopReach = 0.30f,
            WetBase = 1.80f,
            TideHeight = 0f,
            MossColor = new Color(0.05f, 0.08f, 0.07f, 1f),
            LichenColor = new Color(0.30f, 0.38f, 0.40f, 1f),
            LichenAmount = 0f,
            MossSaturation = 0f,
            StreakAmount = 0.35f,
            // At the sheet's 3 m tile and 1.35 the veins covered every wall in a
            // dense neon web, day and night (muse13, screenshots); at 8 m and 0.8
            // gpt2's fourth trial still read the night wall as a wall of squiggles
            // (the same branching repeated over both walls and the floor). A wider
            // tile (muse21 round 1, 16 m) only made the same web's lines thicker,
            // because the shader samples uv / VeinTile: the lines' world width
            // grows with the tile. Round 2 therefore goes the other way: a
            // smaller tile for hair-thin lines and a much lower intensity, so at
            // night only the brightest cores of the veins stay above the black
            // stone (map coverage above a quarter of full white is ~15%, above
            // 60/255 only ~3%) and most of a wall stays black (sheet §1).
            // The second look (muse26): the vein map itself is sparser now
            // (glebia.py v2: fewer walks, gaps, breathing width) and the shader
            // gates it with macro noise and a rotated second sample, so the
            // branching no longer visibly repeats; the intensity rises a little
            // to keep the surviving cores readable at night.
            VeinIntensity = 0.38f,
            VeinColor = new Color(0.55f, 1.5f, 1.7f, 1f),
            VeinTile = 5f,

            UsesDryGround = false,
            // No earth at all (muse26): the first look still had the ground
            // shader's soil layer (its _SoilCover was never written by any
            // profile) with leaf litter on it (_SoilLeaves, material's 0.45),
            // brown mud and dirt, so the floor read as autumn forest floor
            // (look_glebia_day_v2). Now: bare slabs darkened cold by
            // GroundTint, near-black gravel in the joints (the dirt layer at
            // a low amount in an almost black colour), still puddles, no mud,
            // no soil, no leaves anywhere.
            MudAmount = 0f,
            PuddleLevel = 0.60f,
            LeavesAtWalls = 0f,
            LeavesScatter = 0f,
            LeavesCover = 0f,
            SoilCover = 0f,
            SoilLeaves = 0f,
            GroundTint = new Color(0.38f, 0.41f, 0.46f, 1f),
            DirtAmount = 0.12f,
            DirtColor = new Color(0.030f, 0.035f, 0.042f, 1f),
            JointMoss = 0f,
            SoilMoss = 0f,
            SoilEdge = 0.6f,
            LitterDrift = 0f,
            Underfoot = GroundCover.Paving,
            SunkTint = new Color(0.010f, 0.012f, 0.014f, 1f),
            ShoreStones = 0f,

            GrassAmount = 0f,
            IvyThresholdShift = 0.50f,
            ReedRate = 0f,
            FernAmount = 0f,
            IvyLeafShare = 0f,
            FoliageDryness = 1.0f,

            EnemySpotScale = 1.8f,
            GreatTreeScale = 0f,
        };

        /// <summary>The profile of a land.</summary>
        public static LandProfile Of(LandKind land)
        {
            switch (land)
            {
                case LandKind.MistyMarshes:
                    return Marsh;
                case LandKind.HunterQuarter:
                    return HunterQuarter;
                case LandKind.Popielisko:
                    return Popielisko;
                case LandKind.BladeMury:
                    return BladeMury;
                case LandKind.Glebia:
                    return Glebia;
                case LandKind.DeadForest:
                    return DeadForest;
                default:
                    return Overgrown;
            }
        }
    }
}
