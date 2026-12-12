using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Editor.World;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.Props
{
    public static class HunterQuarterBuilder
    {
        public const string Folder = PropSetBuilder.PropFolder + "/HunterQuarter";
        private const string Materials = PropSetBuilder.MaterialFolder + "/M_Prop_";

        [MenuItem("Tools/Labyrinth/Build Hunter Quarter Models")]
        public static void Build()
        {
            var surfaces = new Dictionary<string, Material>
            {
                ["rough_wood"] = Surface("rough_wood", new Color(.30f, .26f, .215f)),
                ["hessian_230"] = Surface("hessian_230", new Color(.51f, .43f, .32f)),
                ["rough_linen"] = Surface("rough_linen", new Color(.39f, .35f, .28f)),
                ["rusty_metal_02"] = Surface("rusty_metal_02", new Color(.24f, .19f, .16f)),
                ["banner"] = Surface("banner", new Color(.42f, .34f, .28f)),
                ["bone"] = AssetDatabase.LoadAssetAtPath<Material>(Materials + "bone.mat")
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
                var mapped = importer.GetExternalObjectMap();
                bool changed = false;
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var surface in renderer.sharedMaterials)
                {
                    if (surfaces.ContainsValue(surface)) continue;
                    var slot = new AssetImporter.SourceAssetIdentifier(typeof(Material), surface.name);
                    if (!surfaces.TryGetValue(slot.name, out Material mat) || !mat)
                        throw new InvalidDataException(path + " missing surface " + slot.name);
                    if (mapped.TryGetValue(slot, out Object old) && old == mat) continue;
                    importer.AddRemap(slot, mat);
                    changed = true;
                }
                if (changed || EditorJsonUtility.ToJson(importer) != before)
                    importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
        }

        private static Material Surface(string name, Color tint)
        {
            string prefix = Folder + "/textures/" + (name == "banner" ? "rough_linen" : name);
            string color = name == "banner" ? Folder + "/textures/antlers.png" : prefix + "_diff_1k.jpg";
            var mat = WorldMaterialBuilder.LoadOrCreateMaterial(Materials + "HQ_" + name + ".mat",
                Shader.Find(PropSetBuilder.PropShaderName));
            WorldMaterialBuilder.ResetToShaderDefaults(mat);
            mat.SetTexture("_BaseMap", Map(color, true));
            mat.SetTexture("_NormalMap", Map(prefix + "_nor_gl_1k.jpg", false, true));
            mat.SetTexture("_MaskMap", Map(prefix + "_arm_1k.jpg", false));
            mat.SetVector("_Calibration", new Vector4(WorldMaskPacker.AverageLinearLuminance(color), 0, 0, 0));
            mat.SetColor("_Tint", tint);
            mat.SetFloat("_Saturation", name == "banner" ? .85f : .32f);
            mat.SetFloat("_Metallic", name == "rusty_metal_02" ? .72f : 0f);
            mat.SetFloat("_MossAmount", 0f);
            mat.SetFloat("_Smoothness", .56f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D Map(string path, bool color, bool normal = false)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            string before = EditorJsonUtility.ToJson(importer);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = color;
            importer.maxTextureSize = 1024;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.alphaSource = TextureImporterAlphaSource.None;
            if (EditorJsonUtility.ToJson(importer) != before) importer.SaveAndReimport();
            return WorldMaterialBuilder.LoadTexture(path);
        }
    }
}
