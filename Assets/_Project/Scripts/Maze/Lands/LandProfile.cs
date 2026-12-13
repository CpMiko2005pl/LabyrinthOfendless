using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Lands
{
    /// <summary>
    /// How a land looks on the maze's side: its stone and ground (as changes to the world
    /// materials), its standing water and its plants. <see cref="LandProfiles"/> holds one per
    /// <see cref="LandKind"/>; the generator, the mesh builder, the vegetation and the
    /// materials read them from there and never ask which land they are in. The sky, the fog
    /// and the weather of a land live on the environment's side (LandAtmospheres).
    /// Treat an instance as read-only: worker threads read it.
    /// </summary>
    public sealed class LandProfile
    {
        public LandProfile(LandKind land)
        {
            Land = land;
        }

        public LandKind Land { get; }

        // ---- Standing water ----

        /// <summary>
        /// Share of the nodes of a region that may flood which do (0: the land has no standing
        /// water). The flooded nodes come in stretches decided by low-frequency noise.
        /// </summary>
        public float FloodShare { get; set; }

        /// <summary>Metres per unit of the noise that picks the flooded stretches.</summary>
        public float FloodNoiseScale { get; set; } = 34f;

        /// <summary>How far the floor of a flooded stretch is sunk below the dry floor, metres.</summary>
        public float FloodDepth { get; set; } = 0.3f;

        /// <summary>Height of the water surface relative to the dry floor, metres (a little below it).</summary>
        public float WaterSurface { get; set; } = -0.04f;

        public bool HasStandingWater => FloodShare > 0f;

        /// <summary>
        /// Chance of a dry island at a lattice point deep inside the water of a chamber (with
        /// water at least 4 m all round); 0 for none.
        /// </summary>
        public float IslandChance { get; set; }

        /// <summary>Multiplies the chance of a reed clump out in the water of a chamber.</summary>
        public float ChamberReeds { get; set; } = 1f;

        // ---- Stone: multipliers and values for a copy of the wall material ----

        /// <summary>Multiplies the average colour of both stones: darker and greener in a marsh.</summary>
        public Color StoneTint { get; set; } = Color.white;

        public float MossAmount { get; set; } = 1f;

        /// <summary>Multiplies how far the moss hangs below the wall tops.</summary>
        public float MossTopReach { get; set; } = 1f;

        /// <summary>Multiplies the height of the damp base.</summary>
        public float WetBase { get; set; } = 1f;

        /// <summary>Height of the algae band at the foot of the walls, metres; 0 for none.</summary>
        public float TideHeight { get; set; }

        public Color TideColor { get; set; } = new Color(0.42f, 0.46f, 0.30f, 1f);

        /// <summary>Average colour of the moss (alpha 0: the material's own). Dead brown in a dry land.</summary>
        public Color MossColor { get; set; } = new Color(0f, 0f, 0f, 0f);

        /// <summary>Colour of the lichen (alpha 0: the material's own).</summary>
        public Color LichenColor { get; set; } = new Color(0f, 0f, 0f, 0f);

        /// <summary>Amount of lichen; below 0 the material's own.</summary>
        public float LichenAmount { get; set; } = -1f;

        /// <summary>Amount of weathering streaks; below 0 the material's own.</summary>
        public float StreakAmount { get; set; } = -1f;

        /// <summary>How much of the moss scan's own colour stays (low: the moss takes <see cref="MossColor"/>); below 0 the material's own.</summary>
        public float MossSaturation { get; set; } = -1f;

        /// <summary>The film the stone takes where moss is about to grow, multiplied (alpha 0: the material's own green).</summary>
        public Color StainColor { get; set; } = new Color(0f, 0f, 0f, 0f);

        /// <summary>Multiplies how much of the stone scans' own colour stays: below 1 the stone turns greyer.</summary>
        public float StoneSaturation { get; set; } = 1f;

        /// <summary>
        /// Strength of the glowing veins in the stone (Głębia, docs/krainy/glebia.md §1):
        /// the wall and ground shaders add the vein emissive map times
        /// <see cref="VeinColor"/> times this as emission. 0 (the default) leaves every
        /// other land's stone exactly as before: no emission at all.
        /// </summary>
        public float VeinIntensity { get; set; }

        /// <summary>Colour the veins glow with (HDR allowed); only read where <see cref="VeinIntensity"/> is above 0.</summary>
        public Color VeinColor { get; set; } = new Color(0f, 0f, 0f, 0f);

        /// <summary>Metres per tile of the vein emissive map; only read where <see cref="VeinIntensity"/> is above 0.</summary>
        public float VeinTile { get; set; } = 3f;

        /// <summary>
        /// Strength of the fire soot and heat bleach on the stone (Popielisko,
        /// docs/krainy/popielisko.md): the wall shader raises soot tongues from the
        /// ground and pales heat-bleached cracked patches. 0 (the default) leaves
        /// every other land's stone exactly as before.
        /// </summary>
        public float SootAmount { get; set; }

        /// <summary>Colour of the soot (alpha 0: the material's own); only read where <see cref="SootAmount"/> is above 0.</summary>
        public Color SootColor { get; set; } = new Color(0f, 0f, 0f, 0f);

        /// <summary>Colour of the heat-bleached stone (alpha 0: the material's own); only read where <see cref="SootAmount"/> is above 0.</summary>
        public Color SootBleachColor { get; set; } = new Color(0f, 0f, 0f, 0f);

        // ---- Ground ----

        /// <summary>
        /// The land's ground starts from the dry ground material (thick dry leaf litter and
        /// twiggy forest soil instead of the moist leaves and the stony dirt).
        /// </summary>
        public bool UsesDryGround { get; set; }

        /// <summary>
        /// The land's ground starts from the ash ground material (a grey-white ash
        /// cover over charred earth) instead of the dry one; Popielisko only. While
        /// that material is missing the land falls back to the dry ground.
        /// </summary>
        public bool UsesAshGround { get; set; }

        public float MudAmount { get; set; } = -1f;

        public float PuddleLevel { get; set; } = -1f;

        public float LeavesAtWalls { get; set; } = -1f;

        /// <summary>Leaves scattered away from the walls; below 0 the material's own.</summary>
        public float LeavesScatter { get; set; } = -1f;

        /// <summary>
        /// A carpet of leaf litter over the whole floor, 0..1 (Labyrinth/Ground _LeavesCover):
        /// thick against the walls and in corners, thin in the middle where the paving shows.
        /// Below 0 the material's own (none).
        /// </summary>
        public float LeavesCover { get; set; } = -1f;

        public float DirtAmount { get; set; } = -1f;

        /// <summary>Average colour of the leaf litter (alpha 0: the material's own).</summary>
        public Color LeavesColor { get; set; } = new Color(0f, 0f, 0f, 0f);

        /// <summary>Saturation of the leaf litter kept from the scan; below 0 the material's own.</summary>
        public float LeavesSaturation { get; set; } = -1f;

        /// <summary>Average colour of the dirt layer (alpha 0: the material's own).</summary>
        public Color DirtColor { get; set; } = new Color(0f, 0f, 0f, 0f);

        public float JointMoss { get; set; } = -1f;

        public float SoilMoss { get; set; } = -1f;

        /// <summary>How far the soil layer closes over the paving (Labyrinth/Ground _SoilCover); below 0 the material's own. 0 in Głębia: bare black slabs, no earth at all.</summary>
        public float SoilCover { get; set; } = -1f;

        /// <summary>Leaf litter lying on the soil (Labyrinth/Ground _SoilLeaves); below 0 the material's own. 0 in Głębia: nothing has ever grown there to fall.</summary>
        public float SoilLeaves { get; set; } = -1f;

        /// <summary>Multiplies the average colour of the ground slabs and cobbles; white (the default) leaves them exactly as they are.</summary>
        public Color GroundTint { get; set; } = Color.white;

        /// <summary>
        /// Height of the leaf drifts against the walls, metres: the ground lattice points at a
        /// wall foot are raised by up to this much (more in inside corners), so the litter has
        /// real depth there. 0 for a flat floor.
        /// </summary>
        public float LitterDrift { get; set; }

        /// <summary>What the player walks on in this land, away from water (<see cref="GroundCover"/>).</summary>
        public GroundCover Underfoot { get; set; } = GroundCover.Paving;

        /// <summary>Tint of whatever lies under the water: the cistern basins and the flooded floor.</summary>
        public Color SunkTint { get; set; } = new Color(0f, 0f, 0f, 0f);

        /// <summary>
        /// How much stony, littered mud (the dirt layer) gathers around the waterline of the
        /// standing water, 0..1. Only read in a land with standing water.
        /// </summary>
        public float ShoreStones { get; set; }

        /// <summary>Height of the soaked band above the waterline, metres.</summary>
        public float WaterLineBand { get; set; } = 0.12f;

        /// <summary>How far the noise breaks the edge of the soil (and of the mud of the banks), 0..1; below 0 the material's own.</summary>
        public float SoilEdge { get; set; } = -1f;

        // ---- Water ----

        public Color WaterDeep { get; set; } = new Color(0.028f, 0.037f, 0.032f, 1f);

        public Color WaterShallow { get; set; } = new Color(0.09f, 0.11f, 0.07f, 1f);

        public float WaterAbsorption { get; set; } = 3.5f;

        public float WaterOpacity { get; set; } = 0.97f;

        public float WaterRipples { get; set; } = 0.35f;

        /// <summary>Strength of the sky in the water (Labyrinth/Water _ReflectionStrength).</summary>
        public float WaterReflection { get; set; } = 0.6f;

        /// <summary>Strength of the sun's glint on the water.</summary>
        public float WaterGlint { get; set; } = 3f;

        /// <summary>Share of the sky reflection left where the walls hide the sky.</summary>
        public float WaterSkyOcclusion { get; set; } = 0.25f;

        /// <summary>Metres per tile of the fine ripples.</summary>
        public float WaterRippleTile { get; set; } = -1f;

        /// <summary>Colour of the walls mirrored in the water (times the light of the sky).</summary>
        public Color WaterWallColor { get; set; } = new Color(0f, 0f, 0f, 0f);

        /// <summary>Brightness of the wet line where the water meets the ground.</summary>
        public float WaterShoreLine { get; set; } = -1f;

        /// <summary>Duckweed on the standing water where things gather (walls, dead ends, reeds), 0..1.</summary>
        public float WaterDuckweed { get; set; } = -1f;

        /// <summary>Fallen leaves floating on the standing water, 0..1.</summary>
        public float WaterLeaves { get; set; } = -1f;

        // ---- Vegetation ----

        /// <summary>Multiplies the chance of every tuft of ordinary grass.</summary>
        public float GrassAmount { get; set; } = 1f;

        /// <summary>
        /// Added to the threshold the ivy noise must pass: above 0 fewer walls are overgrown.
        /// </summary>
        public float IvyThresholdShift { get; set; }

        /// <summary>Chance of a reed clump in a cell of shallow water or wet bank; 0 for none.</summary>
        public float ReedRate { get; set; }

        /// <summary>Multiplies the chance of every fern.</summary>
        public float FernAmount { get; set; } = 1f;

        /// <summary>Share of the ivy's leaves that grow (1: all); the vines stay, bare where the leaves are missing.</summary>
        public float IvyLeafShare { get; set; } = 1f;

        /// <summary>Multiplies the thickness of the ivy's stems: old woody vines where they are bare.</summary>
        public float IvyStemScale { get; set; } = 1f;

        /// <summary>
        /// How dead the plants are, 0..1: 0 keeps the foliage materials as they are; above it a
        /// copy for the land turns that share of the leaves, blades and fronds dry and brown.
        /// </summary>
        public float FoliageDryness { get; set; }

        /// <summary>Colour of the dry foliage (gamma, as in the Inspector), used where <see cref="FoliageDryness"/> is above 0.</summary>
        public Color FoliageDryColor { get; set; } = new Color(0.55f, 0.45f, 0.27f, 1f);

        // ---- Dressing and population ----

        /// <summary>The dead trees, fallen trunks and roots of a forest land; null for none.</summary>
        public ForestDressing Forest { get; set; }

        /// <summary>Multiplies the number of places where enemies may start in a region of the land.</summary>
        public float EnemySpotScale { get; set; } = 1f;

        /// <summary>Multiplies the chance of a great tree on the skyline of a region of the land.</summary>
        public float GreatTreeScale { get; set; } = 1f;

        /// <summary>Changes a copy of a foliage material into this land's plants (dry and brown in a dead land).</summary>
        /// <param name="part">0 ivy, 1 grass, 2 ferns, 3 reeds.</param>
        public void ApplyToFoliage(Material material, int part)
        {
            if (material == null || FoliageDryness <= 0f)
            {
                return;
            }

            // Ferns die first and go darkest; grass bleaches to straw.
            float dryness = Mathf.Clamp01(FoliageDryness * (part == 2 ? 1.15f : 1f));
            Color dry = part == 1 ? Color.Lerp(FoliageDryColor, new Color(0.70f, 0.62f, 0.42f, 1f), 0.45f)
                : part == 2 ? FoliageDryColor * 0.8f
                : FoliageDryColor;
            Set(material, "_DryAmount", dryness);
            if (material.HasProperty("_DryColor"))
            {
                material.SetColor("_DryColor", dry);
            }

            // Whatever stays green is grey-olive and dull, and less light passes a dead leaf.
            if (material.HasProperty("_Tint"))
            {
                Color tint = material.GetColor("_Tint");
                material.SetColor("_Tint", Color.Lerp(tint, dry * 0.75f, 0.5f * dryness));
            }

            Scale(material, "_Saturation", Mathf.Lerp(1f, 0.7f, dryness));
            Scale(material, "_Translucency", Mathf.Lerp(1f, 0.45f, dryness));
            if (material.HasProperty("_TranslucencyColor"))
            {
                material.SetColor("_TranslucencyColor", Color.Lerp(material.GetColor("_TranslucencyColor"), new Color(0.95f, 0.70f, 0.35f, 1f), dryness));
            }

            Scale(material, "_Smoothness", Mathf.Lerp(1f, 0.6f, dryness));
        }

        /// <summary>Changes a copy of the wall material into this land's stone.</summary>
        public void ApplyToWall(Material material)
        {
            if (material == null)
            {
                return;
            }

            Multiply(material, "_StoneAColor", StoneTint);
            Multiply(material, "_StoneBColor", StoneTint);
            Scale(material, "_StoneASaturation", StoneSaturation);
            Scale(material, "_StoneBSaturation", StoneSaturation);
            SetColor(material, "_StainColor", StainColor);
            Scale(material, "_MossAmount", MossAmount);
            Scale(material, "_MossTopReach", MossTopReach);
            Scale(material, "_WetBaseHeight", WetBase);
            if (material.HasProperty("_TideHeight"))
            {
                material.SetFloat("_TideHeight", TideHeight);
                material.SetColor("_TideColor", TideColor);
            }

            SetColor(material, "_MossColor", MossColor);
            SetColor(material, "_LichenColor", LichenColor);
            Set(material, "_LichenAmount", LichenAmount);
            Set(material, "_StreakAmount", StreakAmount);
            Set(material, "_MossSaturation", MossSaturation);
            ApplyVeins(material);
            ApplySoot(material);
        }

        /// <summary>Changes a copy of the ground material into this land's ground.</summary>
        public void ApplyToGround(Material material)
        {
            if (material == null)
            {
                return;
            }

            Set(material, "_MudAmount", MudAmount);
            Set(material, "_PuddleLevel", PuddleLevel);
            Set(material, "_LeavesAtWalls", LeavesAtWalls);
            Set(material, "_LeavesScatter", LeavesScatter);
            Set(material, "_LeavesCover", LeavesCover);
            Set(material, "_DirtAmount", DirtAmount);
            Set(material, "_JointMoss", JointMoss);
            Set(material, "_SoilMoss", SoilMoss);
            Set(material, "_SoilCover", SoilCover);
            Set(material, "_SoilLeaves", SoilLeaves);
            Multiply(material, "_SlabColor", GroundTint);
            Multiply(material, "_CobbleColor", GroundTint);
            SetColor(material, "_LeavesColor", LeavesColor);
            Set(material, "_LeavesSaturation", LeavesSaturation);
            SetColor(material, "_DirtColor", DirtColor);
            if (SunkTint.a > 0f && material.HasProperty("_BasinTint"))
            {
                material.SetColor("_BasinTint", SunkTint);
            }

            ApplyVeins(material);
            Set(material, "_SoilEdge", SoilEdge);
            if (HasStandingWater && material.HasProperty("_WaterLine"))
            {
                material.SetFloat("_WaterLine", WaterSurface);
                material.SetFloat("_WaterLineBand", WaterLineBand);
                material.SetFloat("_ShoreStones", ShoreStones);
            }
        }

        /// <summary>Gives a copy of the water material this land's water.</summary>
        public void ApplyToWater(Material material)
        {
            if (material == null)
            {
                return;
            }

            if (material.HasProperty("_DeepColor"))
            {
                material.SetColor("_DeepColor", WaterDeep);
                material.SetColor("_ShallowColor", WaterShallow);
            }

            Set(material, "_Absorption", WaterAbsorption);
            Set(material, "_Opacity", WaterOpacity);
            Set(material, "_RippleStrength", WaterRipples);
            Set(material, "_ReflectionStrength", WaterReflection);
            Set(material, "_SpecularStrength", WaterGlint);
            Set(material, "_SkyOcclusionFloor", WaterSkyOcclusion);
            Set(material, "_RippleScale", WaterRippleTile);
            Set(material, "_ShoreLine", WaterShoreLine);
            Set(material, "_DuckweedAmount", WaterDuckweed);
            Set(material, "_LeavesAmount", WaterLeaves);
            if (WaterWallColor.a > 0f && material.HasProperty("_WallColor"))
            {
                material.SetColor("_WallColor", WaterWallColor);
            }
        }

        // The veins of Głębia (sheet §1): written on every land's copy, zero everywhere
        // but there, so the other lands render exactly as before. Guarded like
        // _TideHeight, so a material without the vein properties is left alone.
        private void ApplyVeins(Material material)
        {
            if (material.HasProperty("_VeinIntensity"))
            {
                material.SetFloat("_VeinIntensity", VeinIntensity);
                material.SetColor("_VeinColor", VeinColor);
                material.SetFloat("_VeinTile", VeinTile);
            }
        }

        // The fire soot of Popielisko: written on every land's wall copy, zero
        // everywhere but there, so the other lands render exactly as before.
        private void ApplySoot(Material material)
        {
            if (material.HasProperty("_SootAmount"))
            {
                material.SetFloat("_SootAmount", SootAmount);
                SetColor(material, "_SootColor", SootColor);
                SetColor(material, "_SootBleachColor", SootBleachColor);
            }
        }

        private static void Multiply(Material material, string name, Color tint)
        {
            if (material.HasProperty(name))
            {
                Color color = material.GetColor(name);
                material.SetColor(name, new Color(color.r * tint.r, color.g * tint.g, color.b * tint.b, color.a));
            }
        }

        private static void Scale(Material material, string name, float factor)
        {
            if (material.HasProperty(name) && !Mathf.Approximately(factor, 1f))
            {
                material.SetFloat(name, material.GetFloat(name) * factor);
            }
        }

        private static void SetColor(Material material, string name, Color color)
        {
            if (color.a > 0f && material.HasProperty(name))
            {
                material.SetColor(name, color);
            }
        }

        private static void Set(Material material, string name, float value)
        {
            if (value >= 0f && material.HasProperty(name))
            {
                material.SetFloat(name, value);
            }
        }
    }
}
