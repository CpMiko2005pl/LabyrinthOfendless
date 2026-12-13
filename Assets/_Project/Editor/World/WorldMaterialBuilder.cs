using System.Globalization;
using System.IO;
using System.Text;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// Builds everything the generated maze needs to be drawn as stone instead of grey boxes:
    /// texture import settings, the packed masks and the noise texture, the wall and ground
    /// materials and the <see cref="MazeVisualSettings"/> asset the world loads.
    /// <para>
    /// Safe to run again: it overwrites what it made before and creates nothing twice. The
    /// materials are rebuilt from the shader's default property values plus the textures and
    /// measurements set here, so the look is tuned in the Properties block of the shaders (or
    /// in <see cref="s_wallLayers"/> and <see cref="s_groundLayers"/> for the choice and scale
    /// of the scans), not in the Inspector: a value changed there is lost on the next build.
    /// </para>
    /// </summary>
    public static class WorldMaterialBuilder
    {
        public const string MenuPath = "Tools/Labyrinth/Build World Materials";

        public const string ScanRoot = "Assets/_Project/Textures";
        public const string TextureFolder = "Assets/_Project/Textures/World";
        public const string MaterialFolder = "Assets/_Project/Materials/World";
        public const string SettingsFolder = "Assets/_Project/Resources/World";

        public const string WallShaderName = "Labyrinth/Stone Wall";
        public const string GroundShaderName = "Labyrinth/Ground";
        public const string WallMaterialPath = MaterialFolder + "/M_LabyrinthWall.mat";
        public const string GroundMaterialPath = MaterialFolder + "/M_LabyrinthGround.mat";
        public const string WaterShaderName = "Labyrinth/Water";
        public const string StandingWaterMaterialPath = MaterialFolder + "/M_StandingWater.mat";
        public const string WetGroundMaterialPath = MaterialFolder + "/M_LabyrinthGround_Wet.mat";
        public const string DryGroundMaterialPath = MaterialFolder + "/M_LabyrinthGround_Dry.mat";
        public const string AshGroundMaterialPath = MaterialFolder + "/M_LabyrinthGround_Ash.mat";
        public const string NoisePath = TextureFolder + "/" + WorldNoiseTexture.AssetName + ".png";

        // The emissive veins of Glebia (docs/krainy/glebia.md §1): the same map serves the
        // walls and the ground. It is bound on every world material, but _VeinIntensity
        // defaults to 0 and only the Glebia profile raises it, so it shows nowhere else.
        public const string VeinEmissivePath = ScanRoot + "/Stone/glebia_black/T_Glebia_black_stone_emissive_1k.png";
        public const string SettingsPath = SettingsFolder + "/" + MazeVisualSettings.ResourceName + ".asset";

        // A healthy tangent-space normal map has vectors of length 1; one saved with a gamma
        // curve (broken_wall_nor_gl_2k.jpg is) comes out near 1.15 and lights wrongly.
        private const float LongestHealthyNormal = 1.06f;

        // Shader slot -> scan. The slot name is the prefix of the shader properties.
        private static readonly (string slot, WorldScan scan)[] s_wallLayers =
        {
            ("StoneA", WorldScan.PolyHaven("Stone", "large_sandstone_blocks_01", 2.8f)),
            ("StoneB", WorldScan.AmbientCg("Stone", "Rock064", 3.0f)),
            ("Moss", WorldScan.AmbientCg("Stone", "Moss004", 1.5f)),
        };

        private static readonly (string slot, WorldScan scan)[] s_groundLayers =
        {
            ("Slab", WorldScan.PolyHaven("Ground", "large_grey_tiles", 3.0f)),
            ("Cobble", WorldScan.PolyHaven("Ground", "cobblestone_floor_08", 3.0f)),
            ("Dirt", WorldScan.PolyHaven("Ground", "rocks_ground_02", 2.0f, "col", "height")),
            ("Leaves", WorldScan.PolyHaven("Ground", "forest_leaves_02", 2.0f, "diffuse")),
            ("Mud", WorldScan.PolyHaven("Ground", "brown_mud_03", 1.6f)),
        };

        // The ground of the lands with standing water: the same floors, but dark forest mud
        // with leaf litter in the hollows and under the water, and riverbank mud with stones
        // and weeds as the dirt (which also gathers at the waterline, see _ShoreStones).
        private static readonly (string slot, WorldScan scan)[] s_wetGroundLayers =
        {
            ("Slab", WorldScan.PolyHaven("Ground", "large_grey_tiles", 3.0f)),
            ("Cobble", WorldScan.PolyHaven("Ground", "cobblestone_floor_08", 3.0f)),
            ("Dirt", WorldScan.PolyHaven("Ground", "brown_mud_rocks_01", 2.2f)),
            ("Leaves", WorldScan.PolyHaven("Ground", "forest_leaves_02", 2.0f, "diffuse")),
            ("Mud", WorldScan.PolyHaven("Ground", "mud_forest", 2.0f)),
        };

        // The ground of the dry lands (the Dead Forest): the same floors under a thick carpet of
        // dry, decaying leaves, with twiggy dry forest soil as the dirt between the stones.
        private static readonly (string slot, WorldScan scan)[] s_dryGroundLayers =
        {
            ("Slab", WorldScan.PolyHaven("Ground", "large_grey_tiles", 3.0f)),
            ("Cobble", WorldScan.PolyHaven("Ground", "cobblestone_floor_08", 3.0f)),
            ("Dirt", WorldScan.PolyHaven("Ground", "forest_leaves_04", 2.2f)),
            ("Leaves", WorldScan.PolyHaven("Ground", "dry_decay_leaves", 1.9f)),
            ("Mud", WorldScan.PolyHaven("Ground", "brown_mud_03", 1.6f)),
        };

        // The ground of the ash land (Popielisko, second look pass): the same floors
        // under a grey-white ash cover. The ash plays in the Leaves slot (a fine
        // powder scan, snow_02, graded grey by the land's profile: drifts at the
        // walls, a thin cover on the paving through the leaves fields), and the
        // dirt between the stones is charred earth with burnt crumbs.
        private static readonly (string slot, WorldScan scan)[] s_ashGroundLayers =
        {
            ("Slab", WorldScan.PolyHaven("Ground", "large_grey_tiles", 3.0f)),
            ("Cobble", WorldScan.PolyHaven("Ground", "cobblestone_floor_08", 3.0f)),
            ("Dirt", WorldScan.PolyHaven("Ground", "burned_ground_01", 2.2f)),
            ("Leaves", WorldScan.PolyHaven("Ground", "snow_02", 2.4f)),
            ("Mud", WorldScan.PolyHaven("Ground", "brown_mud_03", 1.6f)),
        };

        [MenuItem(MenuPath, priority = 20)]
        public static void BuildFromMenu()
        {
            Debug.Log(Build());
        }

        /// <summary>Builds or refreshes all world material assets and returns a short report.</summary>
        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "[Labyrinth] Stop Play Mode before building the world materials.";
            }

            var report = new StringBuilder("[Labyrinth] World materials built.\n");

            Shader wallShader = Shader.Find(WallShaderName);
            Shader groundShader = Shader.Find(GroundShaderName);
            if (wallShader == null || groundShader == null)
            {
                return $"[Labyrinth] Shader '{WallShaderName}' or '{GroundShaderName}' was not found; nothing built.";
            }

            EnsureFolder(TextureFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(SettingsFolder);

            int written = 0;
            written += WriteTexture(NoisePath, WorldNoiseTexture.EncodePng()) ? 1 : 0;
            foreach ((string _, WorldScan scan) in s_wallLayers)
            {
                written += WriteMask(scan) ? 1 : 0;
            }

            foreach ((string _, WorldScan scan) in s_groundLayers)
            {
                written += WriteMask(scan) ? 1 : 0;
            }

            foreach ((string _, WorldScan scan) in s_wetGroundLayers)
            {
                written += WriteMask(scan) ? 1 : 0;
            }

            foreach ((string _, WorldScan scan) in s_dryGroundLayers)
            {
                written += WriteMask(scan) ? 1 : 0;
            }

            foreach ((string _, WorldScan scan) in s_ashGroundLayers)
            {
                written += WriteMask(scan) ? 1 : 0;
            }

            int reimported = WorldTextureImportRules.Apply(ScanRoot + "/Stone", ScanRoot + "/Ground", TextureFolder);
            reimported += WaterTextureImportRules.Apply();
            report.Append($"Textures: {written} written, {reimported} import settings changed.\n");

            Texture2D noise = AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
            Texture2D veins = AssetDatabase.LoadAssetAtPath<Texture2D>(VeinEmissivePath);
            if (veins == null)
            {
                report.Append($"Vein emissive map not found at {VeinEmissivePath}: Glebia's veins will not glow.\n");
            }

            Material wall = LoadOrCreateMaterial(WallMaterialPath, wallShader);
            ResetToShaderDefaults(wall);
            foreach ((string slot, WorldScan scan) in s_wallLayers)
            {
                AssignLayer(wall, slot, scan, report);
            }

            wall.SetTexture("_NoiseMap", noise);
            wall.SetTexture("_VeinEmissive", veins);
            EditorUtility.SetDirty(wall);

            Material ground = LoadOrCreateMaterial(GroundMaterialPath, groundShader);
            ResetToShaderDefaults(ground);
            foreach ((string slot, WorldScan scan) in s_groundLayers)
            {
                AssignLayer(ground, slot, scan, report);
            }

            ground.SetTexture("_NoiseMap", noise);
            ground.SetTexture("_VeinEmissive", veins);
            EditorUtility.SetDirty(ground);

            Material wetGround = LoadOrCreateMaterial(WetGroundMaterialPath, groundShader);
            ResetToShaderDefaults(wetGround);
            foreach ((string slot, WorldScan scan) in s_wetGroundLayers)
            {
                AssignLayer(wetGround, slot, scan, report);
            }

            wetGround.SetTexture("_NoiseMap", noise);
            wetGround.SetTexture("_VeinEmissive", veins);
            EditorUtility.SetDirty(wetGround);

            Material dryGround = LoadOrCreateMaterial(DryGroundMaterialPath, groundShader);
            ResetToShaderDefaults(dryGround);
            foreach ((string slot, WorldScan scan) in s_dryGroundLayers)
            {
                AssignLayer(dryGround, slot, scan, report);
            }

            dryGround.SetTexture("_NoiseMap", noise);
            dryGround.SetTexture("_VeinEmissive", veins);
            EditorUtility.SetDirty(dryGround);

            Material ashGround = LoadOrCreateMaterial(AshGroundMaterialPath, groundShader);
            ResetToShaderDefaults(ashGround);
            foreach ((string slot, WorldScan scan) in s_ashGroundLayers)
            {
                AssignLayer(ashGround, slot, scan, report);
            }

            ashGround.SetTexture("_NoiseMap", noise);
            ashGround.SetTexture("_VeinEmissive", veins);
            EditorUtility.SetDirty(ashGround);

            // The standing water of the lands: the shader's defaults; each land's profile
            // (Scripts/Maze/Lands/LandProfiles.cs) changes a copy of it at run time.
            Shader waterShader = Shader.Find(WaterShaderName);
            Material water = null;
            if (waterShader != null)
            {
                water = LoadOrCreateMaterial(StandingWaterMaterialPath, waterShader);
                ResetToShaderDefaults(water);
                EditorUtility.SetDirty(water);
            }
            else
            {
                report.Append($"Shader '{WaterShaderName}' was not found: no standing water material.\n");
            }

            MazeVisualSettings settings = AssetDatabase.LoadAssetAtPath<MazeVisualSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<MazeVisualSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }

            settings.WallMaterial = wall;
            settings.GroundMaterial = ground;
            settings.StandingWaterMaterial = water;
            settings.WetGroundMaterial = wetGround;
            settings.DryGroundMaterial = dryGround;
            settings.AshGroundMaterial = ashGround;
            // The water textures go to every water surface (cisterns too) as shader globals.
            settings.WaterRipplesA = AssetDatabase.LoadAssetAtPath<Texture2D>(WaterTextureImportRules.RipplesAPath);
            settings.WaterRipplesB = AssetDatabase.LoadAssetAtPath<Texture2D>(WaterTextureImportRules.RipplesBPath);
            settings.WaterRainRings = AssetDatabase.LoadAssetAtPath<Texture2D>(WaterTextureImportRules.RainRingsPath);
            settings.WaterDuckweed = AssetDatabase.LoadAssetAtPath<Texture2D>(WaterTextureImportRules.DuckweedPath);
            settings.WaterLeaves = AssetDatabase.LoadAssetAtPath<Texture2D>(WaterTextureImportRules.LeavesPath);
            EditorUtility.SetDirty(settings);

            AssetDatabase.SaveAssets();
            report.Append($"Materials: {WallMaterialPath}, {GroundMaterialPath}, {WetGroundMaterialPath}, {DryGroundMaterialPath}, {AshGroundMaterialPath}, {StandingWaterMaterialPath}. Settings: {SettingsPath}.");
            return report.ToString();
        }

        private static bool WriteMask(WorldScan scan)
        {
            byte[] png = WorldMaskPacker.Pack(scan.OcclusionPath, scan.OcclusionChannel, scan.RoughnessPath, scan.RoughnessChannel, scan.HeightPath);
            return WriteTexture(scan.MaskPath, png);
        }

        // Writes the file only when its content changes, so a second run touches nothing.
        internal static bool WriteTexture(string assetPath, byte[] png)
        {
            if (File.Exists(assetPath) && BytesEqual(File.ReadAllBytes(assetPath), png))
            {
                return false;
            }

            File.WriteAllBytes(assetPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            return true;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        internal static Material LoadOrCreateMaterial(string path, Shader shader)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            return material;
        }

        // Puts every property back to the default written in the shader, textures to none.
        internal static void ResetToShaderDefaults(Material material)
        {
            Shader shader = material.shader;
            int count = shader.GetPropertyCount();
            for (int i = 0; i < count; i++)
            {
                string name = shader.GetPropertyName(i);
                switch (shader.GetPropertyType(i))
                {
                    case ShaderPropertyType.Color:
                        material.SetColor(name, shader.GetPropertyDefaultVectorValue(i));
                        break;
                    case ShaderPropertyType.Vector:
                        material.SetVector(name, shader.GetPropertyDefaultVectorValue(i));
                        break;
                    case ShaderPropertyType.Float:
                    case ShaderPropertyType.Range:
                        material.SetFloat(name, shader.GetPropertyDefaultFloatValue(i));
                        break;
                    case ShaderPropertyType.Int:
                        material.SetInteger(name, shader.GetPropertyDefaultIntValue(i));
                        break;
                    case ShaderPropertyType.Texture:
                        material.SetTexture(name, null);
                        break;
                }
            }

            material.enableInstancing = false;
        }

        // Textures, real-world scale and measurements of one scan into the properties _<slot>...
        private static void AssignLayer(Material material, string slot, WorldScan scan, StringBuilder report)
        {
            material.SetTexture("_" + slot + "Albedo", LoadTexture(scan.ColorPath));
            material.SetTexture("_" + slot + "Normal", LoadTexture(scan.NormalPath));
            material.SetTexture("_" + slot + "Mask", LoadTexture(scan.MaskPath));
            material.SetFloat("_" + slot + "Tile", scan.MetresPerTile);

            float luminance = WorldMaskPacker.AverageLinearLuminance(scan.ColorPath);
            Vector2 tilt = WorldMaskPacker.NormalTilt(scan.NormalPath, out float normalLength);
            material.SetVector("_" + slot + "Calibration", new Vector4(tilt.x, tilt.y, luminance, 0f));

            // Layers whose scan has a strong colour of its own (moss) also divide out its average colour.
            string averageName = "_" + slot + "Average";
            if (material.HasProperty(averageName))
            {
                // SetVector: the value is linear already and must not be converted like a colour.
                material.SetVector(averageName, WorldMaskPacker.AverageLinearColor(scan.ColorPath));
            }

            report.Append(string.Format(
                CultureInfo.InvariantCulture,
                "  {0} = {1}: {2} m per tile, average luminance {3:F3}, normal tilt ({4:F3}, {5:F3}){6}\n",
                slot, scan.Name, scan.MetresPerTile, luminance, tilt.x, tilt.y,
                normalLength > LongestHealthyNormal ? $" WARNING: normal vectors are {normalLength:F2} long, the map looks gamma-encoded" : string.Empty));
        }

        internal static Texture2D LoadTexture(string path)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                throw new FileNotFoundException($"Texture not found: {path}");
            }

            return texture;
        }

        internal static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            int slash = folder.LastIndexOf('/');
            string parent = folder.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
        }
    }
}
