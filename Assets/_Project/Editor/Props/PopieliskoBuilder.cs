using System.IO;
using LabyrinthOfEndless.Editor.World;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.Props
{
    /// <summary>
    /// Import and materials for the Popielisko props (Models/Props/Popielisko, made by
    /// Tools/blender/props/popielisko.py). Like HunterQuarterBuilder: the FBX keep the
    /// material names charred_wood, ash, soot_iron and ember, and this menu points them
    /// at Labyrinth/Prop materials built from the CC0 scans in the textures folder.
    /// The ember material is URP Lit with an emissive map: it glows at night
    /// but is not a light (no Light component, no FireLightBudget entry).
    /// The ground of the land is the dry ground material with this ash look; the exact
    /// values for the integrator are in docs/krainy/popielisko.md. Footprints (muse4)
    /// read the ash ground material M_Popielisko_AshGround (colour 0.62, 0.60, 0.57).
    /// </summary>
    public static class PopieliskoBuilder
    {
        public const string Folder = PropSetBuilder.PropFolder + "/Popielisko";
        private const string Materials = PropSetBuilder.MaterialFolder + "/M_Prop_";

        /// <summary>Name of the ash ground material the footprints mechanic samples.</summary>
        public const string AshGroundMaterial = "M_Popielisko_AshGround";

        /// <summary>Average sRGB colour of the ash ground (for footprint contrast).</summary>
        public static readonly Color AshGroundColor = new Color(0.62f, 0.60f, 0.57f, 1f);

        [MenuItem("Tools/Labyrinth/Build Popielisko Models")]
        public static void Build()
        {
            Material charred = Surface("charred_wood", "dark_wooden_planks", new Color(0.055f, 0.048f, 0.042f), 0.18f, 0f);
            Material ash = Surface("ash", "burned_ground_01", new Color(0.62f, 0.60f, 0.57f), 0.22f, 0f);
            Material iron = Surface("soot_iron", null, new Color(0.045f, 0.042f, 0.040f), 0.30f, 0.85f,
                PropSetBuilder.PropFolder + "/HunterQuarter/textures/rusty_metal_02");
            // URP Lit, not Labyrinth/Prop: the Prop shader has no emissive map, and the
            // ember must glow (bloom at night) without being a light source.
            var ember = WorldMaterialBuilder.LoadOrCreateMaterial(Materials + "Popielisko_ember.mat",
                Shader.Find("Universal Render Pipeline/Lit"));
            ember.SetTexture("_BaseMap", Map(Folder + "/textures/dark_wooden_planks_diff_1k.jpg", true));
            ember.SetColor("_BaseColor", new Color(0.03f, 0.026f, 0.024f, 1f));
            ember.SetTexture("_EmissionMap", Map(Folder + "/textures/ember_cracks_1k.png", true));
            // Dim smoulder, not neon: the map is already orange, so this only lifts it.
            ember.SetColor("_EmissionColor", new Color(1.8f, 0.55f, 0.14f, 1f));
            ember.EnableKeyword("_EMISSION");
            // EmissiveIsBlack made the Editor strip _EMISSION off the saved material
            // (the strips rendered pure black at night, gpt2's fourth trial); the
            // monolith's vein stone had the same trap (GlebiaBuilder.VeinStone).
            ember.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            ember.enableInstancing = true;
            EditorUtility.SetDirty(ember);
            BuildAshGround();

            var byName = new System.Collections.Generic.Dictionary<string, Material>
            {
                ["charred_wood"] = charred,
                ["ash"] = ash,
                ["soot_iron"] = iron,
                ["ember"] = ember,
            };

            foreach (string file in Directory.GetFiles(Folder, "*.fbx"))
            {
                string path = file.Replace('\\', '/');
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                string before = EditorJsonUtility.ToJson(importer);
                importer.importAnimation = false;
                importer.animationType = ModelImporterAnimationType.None;
                importer.importCameras = false;
                importer.importLights = false;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null)
                {
                    continue;
                }

                bool changed = false;
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var surface in renderer.sharedMaterials)
                {
                    if (surface == null || byName.ContainsValue(surface))
                    {
                        continue;
                    }

                    var slot = new AssetImporter.SourceAssetIdentifier(typeof(Material), surface.name);
                    if (!byName.TryGetValue(slot.name, out Material mat) || !mat)
                    {
                        throw new InvalidDataException(path + " missing surface " + slot.name);
                    }

                    if (importer.GetExternalObjectMap().TryGetValue(slot, out Object old) && old == mat)
                    {
                        continue;
                    }

                    importer.AddRemap(slot, mat);
                    changed = true;
                }

                if (changed || EditorJsonUtility.ToJson(importer) != before)
                {
                    importer.SaveAndReimport();
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Labyrinth] Popielisko models built.");
        }

        private static void BuildAshGround()
        {
            // A URP Lit stand-in that carries the ash colour for tests and for the
            // footprints mechanic; the in-game ground is Labyrinth/Ground driven by
            // LandProfile values from docs/krainy/popielisko.md.
            string path = PropSetBuilder.MaterialFolder + "/" + AshGroundMaterial + ".mat";
            var mat = WorldMaterialBuilder.LoadOrCreateMaterial(path, Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", Map(Folder + "/textures/burned_ground_01_diff_1k.jpg", true));
            mat.SetTexture("_BumpMap", Map(Folder + "/textures/burned_ground_01_nor_gl_1k.jpg", false, true));
            mat.SetColor("_BaseColor", AshGroundColor);
            mat.SetFloat("_Smoothness", 0.08f);
            EditorUtility.SetDirty(mat);
        }

        private static Material Surface(string name, string prefix, Color tint, float saturation, float metallic,
            string textureBase = null)
        {
            string basePath = textureBase ?? Folder + "/textures/" + prefix;
            var mat = WorldMaterialBuilder.LoadOrCreateMaterial(Materials + "Popielisko_" + name + ".mat",
                Shader.Find(PropSetBuilder.PropShaderName));
            WorldMaterialBuilder.ResetToShaderDefaults(mat);
            mat.SetTexture("_BaseMap", Map(basePath + "_diff_1k.jpg", true));
            mat.SetTexture("_NormalMap", Map(basePath + "_nor_gl_1k.jpg", false, true));
            mat.SetTexture("_MaskMap", Map(basePath + "_arm_1k.jpg", false));
            mat.SetVector("_Calibration", new Vector4(WorldMaskPacker.AverageLinearLuminance(basePath + "_diff_1k.jpg"), 0, 0, 0));
            mat.SetColor("_Tint", tint);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_MossAmount", 0f);
            mat.SetFloat("_Smoothness", name == "soot_iron" ? 0.5f : 0.35f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D Map(string path, bool color, bool normal = false)
        {
            path = path.Replace('\\', '/');
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null)
            {
                string before = EditorJsonUtility.ToJson(importer);
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = color;
                importer.maxTextureSize = 1024;
                importer.anisoLevel = 4;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                if (path.EndsWith(".png"))
                {
                    importer.alphaSource = TextureImporterAlphaSource.FromInput;
                }

                if (EditorJsonUtility.ToJson(importer) != before)
                {
                    importer.SaveAndReimport();
                }
            }

            return WorldMaterialBuilder.LoadTexture(path);
        }
    }
}
