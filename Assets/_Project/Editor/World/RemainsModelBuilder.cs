using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// Import settings and Labyrinth/Prop materials of the models made from TRELLIS.2 shapes by
    /// Tools/blender/props/remains.py: the lying skeleton and the seated remains
    /// (Models/Props/Generated/remains) and the trader's hand (Models/Props/Generated/trader_hand).
    /// Each FBX holds &lt;name&gt;_LOD0..2 with one material slot named &lt;name&gt;; the slot is
    /// remapped to M_Prop_&lt;name&gt;, so an instance of the model is ready to place.
    /// <para>
    /// The baked albedo already has the intended colours (old bone, dark rags, pale grey skin), so
    /// the tint is derived from the albedo's own average: the shader keeps the colours and only
    /// grades brightness and saturation. Safe to run again; tune the look here, not in the Inspector.
    /// </para>
    /// </summary>
    public static class RemainsModelBuilder
    {
        public const string MenuPath = "Tools/Labyrinth/Build Remains Models";
        public const string GeneratedFolder = PropSetBuilder.PropFolder + "/Generated";

        private struct Model
        {
            public string Folder;
            public string Name;
            public float Brightness;     // albedo brightness relative to the baked one
            public Color Cast;           // colour cast multiplied into the tint
            public float Saturation;
            public float Moss;
            public float Porosity;
            public float Smoothness;
        }

        private static readonly Model[] s_models =
        {
            new Model
            {
                // Old bone as light as the scanned bones of the prop set (average about 0.55), so the
                // remains of the vignettes still read in the shade of a dead end by day.
                Folder = GeneratedFolder + "/remains", Name = "remains_skeleton", Brightness = 2.25f,
                Cast = new Color(1f, 0.97f, 0.9f), Saturation = 0.55f, Moss = 0.06f, Porosity = 0.8f, Smoothness = 0.6f,
            },
            new Model
            {
                Folder = GeneratedFolder + "/remains", Name = "remains_seated", Brightness = 2.2f,
                Cast = new Color(1f, 0.97f, 0.9f), Saturation = 0.55f, Moss = 0.05f, Porosity = 0.9f, Smoothness = 0.55f,
            },
            new Model
            {
                Folder = GeneratedFolder + "/trader_hand", Name = "trader_hand", Brightness = 1.05f,
                Cast = new Color(1f, 0.98f, 0.96f), Saturation = 0.5f, Moss = 0f, Porosity = 0.6f, Smoothness = 0.7f,
            },
        };

        [MenuItem(MenuPath, priority = 23)]
        public static void BuildFromMenu()
        {
            Debug.Log(Build());
        }

        /// <summary>Applies the import settings, builds the materials and returns a short report.</summary>
        public static string Build()
        {
            Shader shader = Shader.Find(PropSetBuilder.PropShaderName);
            if (shader == null)
            {
                throw new FileNotFoundException("Shader " + PropSetBuilder.PropShaderName + " not found.");
            }

            var report = new StringBuilder("Remains models:\n");
            foreach (Model model in s_models)
            {
                string textures = model.Folder + "/textures";
                int reimported = ApplyTextureImport(textures);
                string albedo = textures + "/" + model.Name + "_diff_1k.png";
                string normal = textures + "/" + model.Name + "_nor_gl_1k.png";
                string mask = textures + "/" + model.Name + "_arm_1k.png";
                string materialPath = PropSetBuilder.MaterialFolder + "/M_Prop_" + model.Name + ".mat";

                Material material = WorldMaterialBuilder.LoadOrCreateMaterial(materialPath, shader);
                WorldMaterialBuilder.ResetToShaderDefaults(material);
                material.SetTexture("_BaseMap", WorldMaterialBuilder.LoadTexture(albedo));
                material.SetTexture("_NormalMap", WorldMaterialBuilder.LoadTexture(normal));
                material.SetTexture("_MaskMap", WorldMaterialBuilder.LoadTexture(mask));
                float average = WorldMaskPacker.AverageLinearLuminance(albedo);
                material.SetVector("_Calibration", new Vector4(average, 0f, 0f, 0f));
                float level = average * model.Brightness;
                material.SetColor("_Tint", new Color(level * model.Cast.r, level * model.Cast.g, level * model.Cast.b));
                material.SetFloat("_Saturation", model.Saturation);
                material.SetFloat("_MossAmount", model.Moss);
                material.SetFloat("_Porosity", model.Porosity);
                material.SetFloat("_Smoothness", model.Smoothness);
                material.SetFloat("_WetDarkening", 0.7f);
                material.SetFloat("_WetSmoothness", 0.45f);
                material.SetFloat("_Variation", 0.1f);
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);

                string fbx = model.Folder + "/" + model.Name + ".fbx";
                bool modelChanged = ApplyModelImport(fbx, model.Name, material);
                report.Append($"  {model.Name}: average linear luminance {average:F3}, {reimported} textures and "
                    + $"{(modelChanged ? "the model" : "no model")} reimported\n");
            }

            AssetDatabase.SaveAssets();
            return report.ToString();
        }

        private static bool ApplyModelImport(string fbx, string slot, Material material)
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
            importer.addCollider = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), material);
            if (EditorJsonUtility.ToJson(importer) == before)
            {
                return false;
            }

            importer.SaveAndReimport();
            return true;
        }

        private static int ApplyTextureImport(string folder)
        {
            int changed = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                {
                    continue;
                }

                string name = Path.GetFileNameWithoutExtension(path);
                bool normal = name.Contains("_nor_gl");
                bool data = name.Contains("_arm");
                string before = EditorJsonUtility.ToJson(importer);
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal && !data;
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
                    changed++;
                }
            }

            return changed;
        }
    }
}
