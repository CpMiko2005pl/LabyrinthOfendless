using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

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

            // A collection that is only loaded from Resources warms nothing in a
            // player build: Unity keeps the variants of a collection in the build
            // (and warms them at startup) only when the collection is registered
            // in Graphics Settings > Preloaded Shaders. Without the registration
            // the built game logged "Warmed 0 variants of 0 shaders in 0.1 ms"
            // (rebuild 4) although this asset held 16 variants of 6 shaders.
            bool registered = RegisterAsPreloaded(collection);
            AssetDatabase.SaveAssets();

            string report = string.Format(
                "Built {0}: {1} variants of {2} shaders from {3} materials; preloaded-shaders registration {4}.",
                CollectionAssetPath, collection.variantCount, collection.shaderCount, materials.Count,
                registered ? "added" : "already present");
            Debug.Log("[ShaderWarmup] " + report);
            return report;
        }

        /// <summary>
        /// Adds the collection to Graphics Settings > Preloaded Shaders through the
        /// serialized settings asset (there is no public property for the list).
        /// Returns false when the collection was already registered.
        /// </summary>
        public static bool RegisterAsPreloaded(ShaderVariantCollection collection)
        {
            var settings = GraphicsSettings.GetGraphicsSettings();
            if (settings == null || collection == null) return false;

            var serialized = new SerializedObject(settings);
            SerializedProperty preloaded = serialized.FindProperty("m_PreloadedShaders");
            if (preloaded == null) return false;

            for (int i = 0; i < preloaded.arraySize; i++)
                if (preloaded.GetArrayElementAtIndex(i).objectReferenceValue == collection)
                    return false;

            preloaded.arraySize++;
            preloaded.GetArrayElementAtIndex(preloaded.arraySize - 1).objectReferenceValue = collection;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(settings);
            return true;
        }
    }
}
