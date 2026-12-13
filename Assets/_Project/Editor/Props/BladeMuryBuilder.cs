using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Editor.World;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.Props
{
    /// <summary>
    /// Blade Mury props (muse5): import settings and materials for the models in
    /// Models/Props/BladeMury (Tools/blender/props/blade_mury.py). The integrator adds
    /// PropKind entries and PropSet sources for these; until then the models only need
    /// correct import and materials so a preview can place them. Does not touch PropSet.
    /// </summary>
    public static class BladeMuryBuilder
    {
        public const string Folder = PropSetBuilder.PropFolder + "/BladeMury";
        private const string Materials = PropSetBuilder.MaterialFolder + "/M_Prop_";
        private const string Tex = Folder + "/textures/";

        [MenuItem("Tools/Labyrinth/Build Blade Mury Models")]
        public static void Build()
        {
            var surfaces = new Dictionary<string, Material>
            {
                // Tints raised by the integrator (muse11): at muse5's values the prop
                // stone read almost black in shade in the real land lighting, the
                // known weakness from the part-1 previews. The bone is a bleached
                // own variant of the shared bone scan, not M_Prop_bone itself, so
                // the other lands keep their darker bones.
                ["white_stone"] = Surface("white_stone", Tex + "white_stone_diff_1k.jpg",
                    Tex + "white_stone_nor_gl_1k.jpg", Tex + "white_stone_arm_1k.jpg",
                    new Color(1.20f, 1.17f, 1.11f), .16f, .5f),
                ["chalk"] = Surface("chalk", Tex + "chalk_diff_1k.jpg",
                    Tex + "chalk_nor_gl_1k.jpg", Tex + "chalk_arm_1k.jpg",
                    new Color(1.02f, 1.01f, .98f), .07f, .38f),
                // The dust drifts (muse27): the same scan blurred until its block
                // joints are gone, matte enough to read as settled bone dust.
                ["chalkdust"] = Surface("chalkdust", Tex + "chalkdust_diff_1k.jpg",
                    Tex + "chalkdust_nor_gl_1k.jpg", Tex + "chalkdust_arm_1k.jpg",
                    new Color(1.04f, 1.02f, .97f), .05f, .25f),
                // The generated skeleton in the loculus of OssuaryPanelC keeps its
                // own atlas from Models/Props/Generated/remains.
                ["remains_skeleton"] = Surface("remains_skeleton",
                    PropSetBuilder.PropFolder + "/Generated/remains/textures/remains_skeleton_diff_1k.png",
                    PropSetBuilder.PropFolder + "/Generated/remains/textures/remains_skeleton_nor_gl_1k.png",
                    PropSetBuilder.PropFolder + "/Generated/remains/textures/remains_skeleton_arm_1k.png",
                    new Color(1.02f, .99f, .92f), .20f, .45f),
                ["pale_cloth"] = Surface("pale_cloth",
                    PropSetBuilder.PropFolder + "/HunterQuarter/textures/rough_linen_diff_1k.jpg",
                    PropSetBuilder.PropFolder + "/HunterQuarter/textures/rough_linen_nor_gl_1k.jpg",
                    PropSetBuilder.PropFolder + "/HunterQuarter/textures/rough_linen_arm_1k.jpg",
                    new Color(.78f, .76f, .72f), .18f, .42f),
                ["bone"] = Surface("bone",
                    PropSetBuilder.PropFolder + "/bones/textures/bone_diff_1k.png",
                    PropSetBuilder.PropFolder + "/bones/textures/bone_nor_gl_1k.png",
                    PropSetBuilder.PropFolder + "/bones/textures/bone_arm_1k.png",
                    new Color(1.02f, .99f, .92f), .15f, .45f),
                ["flower"] = FlowerSurface(),
            };

            foreach (string file in Directory.GetFiles(Folder, "*.fbx"))
            {
                string path = file.Replace('\\', '/');
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (importer == null) continue;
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
                if (model == null) { if (EditorJsonUtility.ToJson(importer) != before) importer.SaveAndReimport(); continue; }
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var surface in renderer.sharedMaterials)
                {
                    if (surface == null || surfaces.ContainsValue(surface)) continue;
                    string key = surface.name.Split('.')[0];
                    if (key.StartsWith("M_Prop_BM_")) key = key.Substring("M_Prop_BM_".Length);
                    else if (key.StartsWith("M_Prop_")) key = key.Substring("M_Prop_".Length);
                    // The remap slot is named after the material in the FBX, which an
                    // earlier run may already have mapped to a built material.
                    var slot = new AssetImporter.SourceAssetIdentifier(typeof(Material), key);
                    foreach (var pair in mapped)
                    {
                        if (pair.Value == surface) slot = pair.Key;
                    }
                    if (!surfaces.TryGetValue(key, out Material mat) || !mat)
                        throw new InvalidDataException(path + " missing surface " + surface.name);
                    if (mapped.TryGetValue(slot, out Object old) && old == mat) continue;
                    importer.AddRemap(slot, mat);
                    changed = true;
                }
                if (changed || EditorJsonUtility.ToJson(importer) != before)
                    importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[BladeMury] Models imported and materials mapped in " + Folder);
        }

        private static Material Surface(string name, string color, string normal, string mask,
            Color tint, float saturation, float smoothness)
        {
            var mat = WorldMaterialBuilder.LoadOrCreateMaterial(Materials + "BM_" + name + ".mat",
                Shader.Find(PropSetBuilder.PropShaderName));
            WorldMaterialBuilder.ResetToShaderDefaults(mat);
            mat.SetTexture("_BaseMap", Map(color, true));
            mat.SetTexture("_NormalMap", Map(normal, false, true));
            mat.SetTexture("_MaskMap", Map(mask, false));
            mat.SetVector("_Calibration", new Vector4(WorldMaskPacker.AverageLinearLuminance(color), 0, 0, 0));
            mat.SetColor("_Tint", tint);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_MossAmount", 0f);
            if (mat.HasProperty("_SkyOcclusionFloor")) mat.SetFloat("_SkyOcclusionFloor", .52f);
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material FlowerSurface()
        {
            string path = Materials + "BM_flower.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            var tex = Map(Tex + "flower_diff_1k.png", true, false, true);
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.32f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.3f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D Map(string path, bool color, bool normal = false, bool alpha = false)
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
                if (alpha) importer.alphaSource = TextureImporterAlphaSource.FromInput;
                if (EditorJsonUtility.ToJson(importer) != before) importer.SaveAndReimport();
            }
            return WorldMaterialBuilder.LoadTexture(path);
        }
    }
}
