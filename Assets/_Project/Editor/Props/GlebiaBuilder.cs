using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Editor.World;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.Props
{
    /// <summary>
    /// Glebia props (muse6 models, integrated by muse13): import settings and materials
    /// for the models in Models/Props/Glebia (Tools/blender/props/glebia.py). Every model
    /// takes one material: the veined emissive stone on the monolith, the black water on
    /// the pool disc, the plain wet black stone on the rest (docs/krainy/glebia.md §3).
    /// The prop set itself is built by Tools/Labyrinth/Build Prop Set, which reads the
    /// materials this maps onto the models. Safe to run again.
    /// </summary>
    public static class GlebiaBuilder
    {
        public const string Folder = PropSetBuilder.PropFolder + "/Glebia";
        public const string MenuPath = "Tools/Labyrinth/Build Glebia Models";

        private const string Tex = Folder + "/textures/";
        private const string BlackStonePath = PropSetBuilder.MaterialFolder + "/M_Glebia_BlackStone.mat";
        private const string VeinStonePath = PropSetBuilder.MaterialFolder + "/M_Glebia_VeinStone.mat";
        private const string BlackWaterPath = WorldMaterialBuilder.MaterialFolder + "/M_Glebia_BlackWater.mat";

        [MenuItem(MenuPath)]
        public static void Build()
        {
            Material stone = BlackStone();
            Material vein = VeinStone();
            Material water = BlackWater();

            var targets = new Dictionary<string, Material>
            {
                ["ShardSmall.fbx"] = stone,
                ["Shard.fbx"] = stone,
                ["SpikeCluster.fbx"] = stone,
                ["SpikeFan.fbx"] = stone,
                ["SpikeBroken.fbx"] = stone,
                ["Monolith.fbx"] = vein,
                ["MonolithLean.fbx"] = vein,
                ["MonolithSplit.fbx"] = vein,
                ["FloatingCluster.fbx"] = stone,
                ["CrackedArch.fbx"] = stone,
                ["BlackPool.fbx"] = water,
            };

            foreach (string file in Directory.GetFiles(Folder, "*.fbx"))
            {
                string path = file.Replace('\\', '/');
                string name = Path.GetFileName(path);
                if (!targets.TryGetValue(name, out Material target) || target == null)
                {
                    throw new InvalidDataException(path + " has no Glebia material");
                }

                Remap(path, target);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[Glebia] Models imported and materials mapped in " + Folder);
        }

        // The plain wet black stone of the shards, the spikes, the arch and the floating
        // fragments: the prop shader over muse6's darkened Rock064 scan (sheet §1).
        private static Material BlackStone()
        {
            var mat = WorldMaterialBuilder.LoadOrCreateMaterial(BlackStonePath,
                Shader.Find(PropSetBuilder.PropShaderName));
            WorldMaterialBuilder.ResetToShaderDefaults(mat);
            mat.SetTexture("_BaseMap", Map(Tex + "black_stone_diff_1k.png", true));
            mat.SetTexture("_NormalMap", Map(Tex + "black_stone_nor_gl_1k.png", false, true));
            mat.SetTexture("_MaskMap", Map(Tex + "black_stone_arm_1k.png", false));
            mat.SetVector("_Calibration", new Vector4(WorldMaskPacker.AverageLinearLuminance(Tex + "black_stone_diff_1k.png"), 0, 0, 0));
            // Second look (muse26): at (0.30, 0.32, 0.36) the calibration lifted the
            // near-black scan back to mid-grey and a shard read as a pale cone in the
            // day frame; obsidian is black and answers with its wet highlights.
            mat.SetColor("_Tint", new Color(0.13f, 0.14f, 0.17f, 1f));
            mat.SetFloat("_Saturation", 0.25f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.85f);
            mat.SetFloat("_MossAmount", 0f);
            if (mat.HasProperty("_WetSmoothness")) mat.SetFloat("_WetSmoothness", 0.8f);
            if (mat.HasProperty("_GlowColor")) mat.SetColor("_GlowColor", new Color(0.25f, 1.6f, 1.9f, 1f));
            if (mat.HasProperty("_GlowPattern")) mat.SetFloat("_GlowPattern", 1f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // The monolith's stone: plain URP Lit, because the prop shader has no emissive
        // map of its own; the veins glow from muse6's emissive map, steady like the
        // walls' average pulse (sheet §1).
        private static Material VeinStone()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(VeinStonePath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, VeinStonePath);
            }

            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            mat.SetTexture("_BaseMap", Map(Tex + "black_stone_diff_1k.png", true));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", Map(Tex + "black_stone_nor_gl_1k.png", false, true));
            mat.SetFloat("_BumpScale", 1f);
            mat.SetTexture("_EmissionMap", Map(Tex + "black_stone_emissive_1k.png", true));
            // Strong, because the map's hair-thin veins average toward black in the
            // mips at any distance: at muse6's 1.4 the monolith read plain black in
            // the night screenshot (muse13). At 3.0 over the old dense map the slab
            // read as a plasma panel (second look, muse26); the v2 map is sparse
            // with gaps, and 2.2 keeps its cores lit without webbing the stone.
            mat.SetColor("_EmissionColor", new Color(2.2f, 2.2f, 2.2f, 1f));
            mat.EnableKeyword("_EMISSION");
            // Without the emissive GI flag the Editor strips _EMISSION back off the
            // saved material (seen by muse13: the monolith rendered plain black).
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetFloat("_Smoothness", 0.55f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // The black pools (sheet §3): the water shader with almost nothing in it, so the
        // disc mirrors the sky and the veins and shows no bottom.
        private static Material BlackWater()
        {
            var mat = WorldMaterialBuilder.LoadOrCreateMaterial(BlackWaterPath,
                Shader.Find(WorldMaterialBuilder.WaterShaderName));
            WorldMaterialBuilder.ResetToShaderDefaults(mat);
            mat.SetColor("_DeepColor", new Color(0.004f, 0.005f, 0.006f, 1f));
            mat.SetColor("_ShallowColor", new Color(0.010f, 0.013f, 0.014f, 1f));
            mat.SetFloat("_Absorption", 24f);
            mat.SetFloat("_Opacity", 0.995f);
            mat.SetFloat("_RippleStrength", 0.03f);
            mat.SetFloat("_ReflectionStrength", 0.35f);
            mat.SetFloat("_SpecularStrength", 0.8f);
            mat.SetFloat("_SkyOcclusionFloor", 0.06f);
            if (mat.HasProperty("_DuckweedAmount")) mat.SetFloat("_DuckweedAmount", 0f);
            if (mat.HasProperty("_LeavesAmount")) mat.SetFloat("_LeavesAmount", 0f);
            if (mat.HasProperty("_RainRings")) mat.SetFloat("_RainRings", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Every material slot of the model onto the one material it takes, the way
        // BladeMuryBuilder maps its surfaces.
        private static void Remap(string path, Material target)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) return;
            string before = EditorJsonUtility.ToJson(importer);
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

            var mapped = importer.GetExternalObjectMap();
            bool changed = false;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
            {
                if (EditorJsonUtility.ToJson(importer) != before) importer.SaveAndReimport();
                return;
            }

            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            foreach (var surface in renderer.sharedMaterials)
            {
                if (surface == null || surface == target) continue;
                string key = surface.name.Split('.')[0];
                // The remap slot is named after the material in the FBX, which an
                // earlier run may already have mapped to a built material.
                var slot = new AssetImporter.SourceAssetIdentifier(typeof(Material), key);
                foreach (var pair in mapped)
                {
                    if (pair.Value == surface) slot = pair.Key;
                }

                if (mapped.TryGetValue(slot, out Object old) && old == target) continue;
                importer.AddRemap(slot, target);
                changed = true;
            }

            if (changed || EditorJsonUtility.ToJson(importer) != before)
                importer.SaveAndReimport();
        }

        private static Texture2D Map(string path, bool color, bool normal = false)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null)
            {
                string before = EditorJsonUtility.ToJson(importer);
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = color;
                importer.maxTextureSize = 1024;
                importer.anisoLevel = 4;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.wrapMode = TextureWrapMode.Repeat;
                if (EditorJsonUtility.ToJson(importer) != before) importer.SaveAndReimport();
            }

            return WorldMaterialBuilder.LoadTexture(path);
        }
    }
}
