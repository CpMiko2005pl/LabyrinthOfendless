using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// Builds the <see cref="ShaderVariantCollection"/> that <see cref="ShaderWarmup"/>
    /// warms while the loading camera is up: the variants a land uses for the first
    /// time deep into a run (Glebia's panorama sky and emissive vein stone, the black
    /// water and stone of its props, and the wall and ground shaders every land
    /// shares). The asset is generated here, never written by hand; run again after
    /// a listed material changes its shader or its keywords.
    /// </summary>
    public static class ShaderWarmupBuilder
    {
        public const string MenuPath = "Tools/Labyrinth/Build Shader Warmup Collection";
        public const string CollectionAssetPath = "Assets/_Project/Resources/" + ShaderWarmup.CollectionResourcePath + ".shadervariants";

        private static readonly string[] MaterialPaths =
        {
            WorldMaterialBuilder.WallMaterialPath,
            WorldMaterialBuilder.GroundMaterialPath,
            WorldMaterialBuilder.WetGroundMaterialPath,
            WorldMaterialBuilder.DryGroundMaterialPath,
            "Assets/_Project/Materials/World/M_Glebia_Sky.mat",
            "Assets/_Project/Materials/World/M_Glebia_BlackWater.mat",
            "Assets/_Project/Materials/Props/M_Glebia_VeinStone.mat",
            "Assets/_Project/Materials/Props/M_Glebia_BlackStone.mat",
        };

        [MenuItem(MenuPath)]
        public static string Build()
        {
            var materials = new List<Material>();
            var missing = new List<string>();
            foreach (string path in MaterialPaths)
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) missing.Add(path);
                else materials.Add(material);
            }

            if (missing.Count > 0)
                return "FAILED: materials not found: " + string.Join(", ", missing);

            ShaderVariantCollection collection = ShaderWarmup.BuildCollection(materials);
            collection.name = "GlebiaVariants";

            string folder = "Assets/_Project/Resources/ShaderWarmup";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/_Project/Resources", "ShaderWarmup");
            if (AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(CollectionAssetPath) != null)
                AssetDatabase.DeleteAsset(CollectionAssetPath);
            AssetDatabase.CreateAsset(collection, CollectionAssetPath);
            AssetDatabase.SaveAssets();

            string report = string.Format(
                "Built {0}: {1} variants of {2} shaders from {3} materials.",
                CollectionAssetPath, collection.variantCount, collection.shaderCount, materials.Count);
            Debug.Log("[ShaderWarmup] " + report);
            return report;
        }
    }
}
