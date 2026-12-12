using System.IO;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Entity.Editor
{
    /// <summary>
    /// Builds Ono's figure asset (<see cref="OnoFigureAsset"/>) in Resources: the model and a
    /// material of its own, darker than the statue it borrows from and without moss.
    /// To use another model, change <see cref="SourceModel"/> (and <see cref="SourceMaterial"/>
    /// if the new model has its own) and run the menu again.
    /// </summary>
    public static class OnoFigureBuilder
    {
        /// <summary>The model Ono is drawn with: the veiled figure made by Tools/blender/creatures/ono_figure.py.</summary>
        public const string SourceModel = "Assets/_Project/Models/Props/Generated/ono_figure/ono_figure.fbx";

        /// <summary>The material whose textures and shader the figure's own material starts from.</summary>
        public const string SourceMaterial = "Assets/_Project/Materials/Props/M_Prop_ono_figure.mat";

        public const string AssetPath = "Assets/_Project/Resources/Entity/OnoFigure.asset";
        public const string MaterialPath = "Assets/_Project/Materials/Entity/M_Ono_Figure.mat";

        [MenuItem("Tools/Labyrinth/Ono/Build Figure")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(SourceModel);
            var source = AssetDatabase.LoadAssetAtPath<Material>(SourceMaterial);
            if (model == null || source == null)
            {
                Debug.LogError($"[Ono] Figure not built: model {(model != null ? "found" : "missing")} at {SourceModel}, material {(source != null ? "found" : "missing")} at {SourceMaterial}.");
                return;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                EnsureFolder(Path.GetDirectoryName(MaterialPath));
                material = new Material(source) { name = Path.GetFileNameWithoutExtension(MaterialPath) };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else
            {
                material.shader = source.shader;
                material.CopyPropertiesFromMaterial(source);
            }

            // Darker than any stone around it, almost colourless, dry and dull, with no moss:
            // it should read as a shape cut out of the night, not as a statue someone left.
            SetColor(material, "_Tint", new Color(0.00055f, 0.00065f, 0.00075f, 1f));
            SetFloat(material, "_Saturation", 0.08f);
            SetFloat(material, "_Variation", 0f);
            SetFloat(material, "_MossAmount", 0f);
            SetFloat(material, "_Smoothness", 0.83f);
            SetFloat(material, "_NormalStrength", 1.45f);
            SetFloat(material, "_Porosity", 0.26f);
            SetFloat(material, "_WetDarkening", 0.58f);
            SetFloat(material, "_WetSmoothness", 0.32f);
            SetFloat(material, "_SkyOcclusionFloor", 0.2f);
            EditorUtility.SetDirty(material);

            var asset = AssetDatabase.LoadAssetAtPath<OnoFigureAsset>(AssetPath);
            if (asset == null)
            {
                EnsureFolder(Path.GetDirectoryName(AssetPath));
                asset = ScriptableObject.CreateInstance<OnoFigureAsset>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            asset.Model = model;
            asset.Material = material;
            // The statue stands on a 0.75 m plinth (a quarter of its height): bury it. A figure
            // made for Ono needs BaseCut 0 and Slender 1.
            asset.Height = 2.6f;
            asset.Sink = 0.04f;
            asset.BaseCut = SourceModel.Contains("veiled_statue") ? 0.26f : 0f;
            asset.Slender = SourceModel.Contains("veiled_statue") ? 0.72f : 1f;
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log("[Ono] Figure built: " + AssetPath + " from " + SourceModel + ".");
        }

        private static void SetColor(Material material, string name, Color value)
        {
            if (material.HasProperty(name))
            {
                material.SetColor(name, value);
            }
        }

        private static void SetFloat(Material material, string name, float value)
        {
            if (material.HasProperty(name))
            {
                material.SetFloat(name, value);
            }
        }

        private static void EnsureFolder(string folder)
        {
            folder = folder.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
