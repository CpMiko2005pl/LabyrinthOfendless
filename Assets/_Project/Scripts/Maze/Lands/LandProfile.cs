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

        // ---- Ground ----

        public float MudAmount { get; set; } = -1f;

        public float PuddleLevel { get; set; } = -1f;

        public float LeavesAtWalls { get; set; } = -1f;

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

        /// <summary>Changes a copy of the wall material into this land's stone.</summary>
        public void ApplyToWall(Material material)
        {
            if (material == null)
            {
                return;
            }

            Multiply(material, "_StoneAColor", StoneTint);
            Multiply(material, "_StoneBColor", StoneTint);
            Scale(material, "_MossAmount", MossAmount);
            Scale(material, "_MossTopReach", MossTopReach);
            Scale(material, "_WetBaseHeight", WetBase);
            if (material.HasProperty("_TideHeight"))
            {
                material.SetFloat("_TideHeight", TideHeight);
                material.SetColor("_TideColor", TideColor);
            }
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
            if (SunkTint.a > 0f && material.HasProperty("_BasinTint"))
            {
                material.SetColor("_BasinTint", SunkTint);
            }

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

        private static void Set(Material material, string name, float value)
        {
            if (value >= 0f && material.HasProperty(name))
            {
                material.SetFloat(name, value);
            }
        }
    }
}
