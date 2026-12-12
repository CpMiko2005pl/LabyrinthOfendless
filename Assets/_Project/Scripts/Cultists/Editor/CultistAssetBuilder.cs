using System.IO;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists.Editor
{
    /// <summary>
    /// Tools/Labyrinth/Cultists/Build Cultist Assets: the four robe materials
    /// (<c>Resources/Cultists/M_Cultist0..3</c>, copies of the Hunters' outfit materials with the
    /// red maps from <c>Tools/cultists/make_robes.py</c>) and the hand torch prefab
    /// (<c>Resources/Cultists/CultistTorch</c>: <c>Models/Props/hand_torch</c> with the wall
    /// torch's wood and head materials).
    /// </summary>
    internal static class CultistAssetBuilder
    {
        private const string OutputFolder = "Assets/_Project/Resources/Cultists";
        private const string HunterMaterials = "Assets/_Project/Models/Characters/Resources/People/M_Hunter";
        private const string HunterMaps = "Assets/_Project/Models/Characters/Resources/People/Hunter";
        private const string RobeMaps = "Assets/_Project/Textures/Cultists/Cultist";
        private const string TorchModel = "Assets/_Project/Models/Props/hand_torch/hand_torch.fbx";
        private const string WoodMaterial = "Assets/_Project/Materials/Props/M_Prop_wet_wood.mat";
        private const string HeadMaterial = "Assets/_Project/Materials/Props/M_Prop_torch_head.mat";

        [MenuItem("Tools/Labyrinth/Cultists/Build Cultist Assets")]
        public static void Build()
        {
            Directory.CreateDirectory(OutputFolder);
            AssetDatabase.Refresh();
            for (int i = 0; i < 4; i++)
            {
                BuildRobe(i);
            }

            BuildTorch();
            AssetDatabase.SaveAssets();
            Debug.Log("[Cultists] Built robe materials and the torch prefab in " + OutputFolder);
        }

        private static void BuildRobe(int index)
        {
            string mapPath = RobeMaps + index + ".jpg";
            if (AssetImporter.GetAtPath(mapPath) is TextureImporter importer && importer.maxTextureSize != 1024)
            {
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            var source = AssetDatabase.LoadAssetAtPath<Material>(HunterMaterials + index + ".mat");
            var hunterMap = AssetDatabase.LoadAssetAtPath<Texture2D>(HunterMaps + index + ".jpg");
            var robeMap = AssetDatabase.LoadAssetAtPath<Texture2D>(mapPath);
            if (source == null || robeMap == null)
            {
                Debug.LogError("[Cultists] Missing " + HunterMaterials + index + ".mat or " + mapPath);
                return;
            }

            var material = new Material(source) { name = "M_Cultist" + index };
            foreach (string property in material.GetTexturePropertyNames())
            {
                if (hunterMap != null && material.GetTexture(property) == hunterMap)
                {
                    material.SetTexture(property, robeMap);
                }
            }

            material.SetTexture("_BaseMap", robeMap);
            Save(material, OutputFolder + "/M_Cultist" + index + ".mat");
        }

        private static void BuildTorch()
        {
            if (AssetImporter.GetAtPath(TorchModel) is ModelImporter model
                && (model.materialImportMode != ModelImporterMaterialImportMode.None || model.importAnimation))
            {
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                model.importAnimation = false;
                model.SaveAndReimport();
            }

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(TorchModel);
            var wood = AssetDatabase.LoadAssetAtPath<Material>(WoodMaterial);
            var head = AssetDatabase.LoadAssetAtPath<Material>(HeadMaterial);
            if (asset == null || wood == null || head == null)
            {
                Debug.LogError("[Cultists] Missing the hand torch model or the wall torch materials.");
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            try
            {
                foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(collider);
                }

                foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.sharedMaterials = new[] { wood, head };
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                }

                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                PrefabUtility.SaveAsPrefabAsset(instance, OutputFolder + "/CultistTorch.prefab");
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static void Save(Material material, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.CopyPropertiesFromMaterial(material);
                existing.shader = material.shader;
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(material);
                return;
            }

            AssetDatabase.CreateAsset(material, path);
        }
    }
}
