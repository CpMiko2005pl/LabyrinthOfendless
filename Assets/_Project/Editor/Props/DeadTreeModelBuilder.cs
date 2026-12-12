using System.IO;
using LabyrinthOfEndless.Editor.World;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.Props
{
    /// <summary>
    /// Import settings and materials of the standing dead trees made by
    /// Tools/blender/props/dead_trees.py: two species (oak, ash), each with a variant
    /// (mirrored, rescaled, one limb broken off) that shares the species' textures.
    /// One Labyrinth/Prop material per species, built from the shader's defaults like the
    /// prop materials of <see cref="PropSetBuilder"/> (dry bark: no moss), and remapped
    /// onto the FBX's material slot so the model can be instantiated as it is.
    /// Safe to run again.
    /// </summary>
    public static class DeadTreeModelBuilder
    {
        public const string MenuPath = "Tools/Labyrinth/Build Dead Tree Models";
        public const string Folder = PropSetBuilder.PropFolder + "/Generated/dead_trees";

        private static readonly (string model, string species)[] s_models =
        {
            ("dead_oak", "dead_oak"),
            ("dead_oak_b", "dead_oak"),
            ("dead_ash", "dead_ash"),
            ("dead_ash_b", "dead_ash"),
        };

        [MenuItem(MenuPath, priority = 23)]
        public static void Build()
        {
            Shader shader = Shader.Find(PropSetBuilder.PropShaderName);
            if (shader == null)
            {
                throw new FileNotFoundException($"Shader {PropSetBuilder.PropShaderName} not found.");
            }

            WorldMaterialBuilder.EnsureFolder(PropSetBuilder.MaterialFolder);
            foreach (string species in new[] { "dead_oak", "dead_ash" })
            {
                ImportTextures(species);
            }

            foreach ((string model, string species) in s_models)
            {
                Material material = BuildMaterial(shader, species);
                ImportModel(Folder + "/" + model + ".fbx", species, material);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[DeadTrees] materials and import settings of " + s_models.Length + " models are up to date.");
        }

        private static string TexturePath(string species, string map) => $"{Folder}/textures/{species}_{map}_1k.png";

        private static void ImportTextures(string species)
        {
            foreach (string map in new[] { "diff", "nor_gl", "arm" })
            {
                string path = TexturePath(species, map);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                {
                    throw new FileNotFoundException("Texture not found: " + path);
                }

                bool normal = map == "nor_gl";
                string before = EditorJsonUtility.ToJson(importer);
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = map == "diff";
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.mipmapEnabled = true;
                importer.isReadable = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = PropSetBuilder.TextureSize;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                if (EditorJsonUtility.ToJson(importer) != before)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        private static Material BuildMaterial(Shader shader, string species)
        {
            string albedo = TexturePath(species, "diff");
            string path = PropSetBuilder.MaterialFolder + "/M_Prop_" + species + ".mat";
            Material material = WorldMaterialBuilder.LoadOrCreateMaterial(path, shader);
            WorldMaterialBuilder.ResetToShaderDefaults(material);
            material.SetTexture("_BaseMap", WorldMaterialBuilder.LoadTexture(albedo));
            material.SetTexture("_NormalMap", WorldMaterialBuilder.LoadTexture(TexturePath(species, "nor_gl")));
            material.SetTexture("_MaskMap", WorldMaterialBuilder.LoadTexture(TexturePath(species, "arm")));
            material.SetVector("_Calibration", new Vector4(WorldMaskPacker.AverageLinearLuminance(albedo), 0f, 0f, 0f));

            // Long dead, dry and grey: the bark family of the props without moss, a little
            // paler and greyer, and slow to darken in the rain (bare wood soaks, bark less so).
            material.SetColor("_Tint", new Color(0.36f, 0.34f, 0.315f));
            material.SetFloat("_Saturation", 0.28f);
            material.SetFloat("_MossAmount", 0f);
            material.SetFloat("_Porosity", 0.85f);
            material.SetFloat("_Smoothness", 0.55f);
            material.SetFloat("_WetDarkening", 0.62f);
            material.SetFloat("_WetSmoothness", 0.4f);
            material.SetFloat("_Variation", 0.1f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ImportModel(string fbx, string species, Material material)
        {
            if (!(AssetImporter.GetAtPath(fbx) is ModelImporter importer))
            {
                throw new FileNotFoundException("Model not found: " + fbx);
            }

            string before = EditorJsonUtility.ToJson(importer);
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.isReadable = false;
            importer.generateSecondaryUV = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            var slot = new AssetImporter.SourceAssetIdentifier(typeof(Material), species);
            bool remap = !importer.GetExternalObjectMap().TryGetValue(slot, out Object mapped) || mapped != material;
            if (remap)
            {
                importer.AddRemap(slot, material);
            }

            if (remap || EditorJsonUtility.ToJson(importer) != before)
            {
                importer.SaveAndReimport();
            }
        }
    }
}
