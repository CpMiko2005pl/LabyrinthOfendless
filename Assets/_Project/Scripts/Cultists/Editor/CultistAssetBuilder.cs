using System.IO;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists.Editor
{
    /// <summary>
    /// Tools/Labyrinth/Cultists/Build Cultist Assets: the robed bodies (<c>Models/Characters/Resources/Cultists/Cultist_*.fbx</c>
    /// from <c>Tools/blender/characters/cultist_robe.py</c>, humanoid with the peasants' bone mapping and
    /// materials) with their robe and mantle materials (<c>Resources/Cultists/M_CultistRobe0..1</c>,
    /// <c>M_CultistMantle</c>), the four older robe materials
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
        private const string BodyFolder = "Assets/_Project/Models/Characters/Resources/Cultists/";
        private const string PeasantFolder = "Assets/_Project/Models/Characters/QuaterniusPeasant/";
        private const string RobeTextures = "Assets/_Project/Models/Characters/Cultists/Textures/";
        private const string WoolMaterial = "Assets/_Project/Models/Characters/Resources/People/Wool.mat";
        private const string WeaveAlbedo = "T_CultistCloth_Detail.png";
        private const string WeaveNormal = "T_CultistCloth_DetailNormal.png";

        // The coarse jute weave of the detail maps (a 27 cm scan) repeats this often over a UV unit (2.1 m
        // of the robe); even, so the sleeves' and hoods' half-unit seams still meet. The mantle's linen is finer.
        private const float RobeWeave = 8f;
        private const float MantleWeave = 12f;

        private enum Import
        {
            Colour,
            Normal,
            Linear,
        }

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
            string bodies = BuildBodies();
            AssetDatabase.SaveAssets();
            Debug.Log("[Cultists] Built robe materials, the torch prefab and the robed bodies in " + OutputFolder + ": " + bodies);
        }

        [MenuItem("Tools/Labyrinth/Cultists/Build Robed Bodies")]
        public static void BuildBodiesMenu()
        {
            string report = BuildBodies();
            AssetDatabase.SaveAssets();
            Debug.Log("[Cultists] " + report);
        }

        /// <summary>Robe and mantle materials and the import of both robed bodies; returns a short report.</summary>
        public static string BuildBodies()
        {
            Material robe0 = BuildCloth("M_CultistRobe0", "T_CultistRobe0.jpg", "T_CultistRobe_Normal.png", "T_CultistRobe_SpecGloss.png", RobeWeave);
            Material robe1 = BuildCloth("M_CultistRobe1", "T_CultistRobe1.jpg", "T_CultistRobe_Normal.png", "T_CultistRobe_SpecGloss.png", RobeWeave);
            Material mantle = BuildCloth("M_CultistMantle", "T_CultistMantle.jpg", "T_CultistMantle_Normal.png", "T_CultistMantle_SpecGloss.png", MantleWeave);
            // The leader's pale shoulder cloth must read at 6 m in the lamp light (muse8 close-up check):
            // lift the tint above white so the mantle separates from the dark oxblood robe.
            if (mantle != null)
            {
                mantle.SetColor("_BaseColor", new Color(1.5f, 1.42f, 1.3f));
                EditorUtility.SetDirty(mantle);
            }

            if (robe0 == null || robe1 == null || mantle == null)
            {
                return "missing robe textures in " + RobeTextures;
            }

            return ConfigureBody("Male", robe0, mantle) + "; " + ConfigureBody("Female", robe0, mantle);
        }

        // URP Lit in the specular setup: the robes' albedo is dark, so the metallic setup's fixed 4 %
        // grey reflection outshone the dye under the lamp; the spec-gloss map keeps wool dull (about 2 %)
        // and gives the dried blood a stiff sheen. The weave comes from the detail maps.
        private static Material BuildCloth(string name, string albedo, string normal, string specGloss, float weave)
        {
            var baseMap = LoadTexture(RobeTextures + albedo, Import.Colour);
            var bumpMap = LoadTexture(RobeTextures + normal, Import.Normal);
            var specMap = LoadTexture(RobeTextures + specGloss, Import.Colour);
            var weaveMap = LoadTexture(RobeTextures + WeaveAlbedo, Import.Linear);
            var weaveBump = LoadTexture(RobeTextures + WeaveNormal, Import.Normal);
            var wool = AssetDatabase.LoadAssetAtPath<Material>(WoolMaterial);
            if (baseMap == null || bumpMap == null || specMap == null || weaveMap == null || weaveBump == null || wool == null)
            {
                Debug.LogError("[Cultists] Missing " + RobeTextures + albedo + ", " + normal + ", " + specGloss
                    + ", the weave maps or " + WoolMaterial);
                return null;
            }

            var material = new Material(wool.shader) { name = name };
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", bumpMap);
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.SetFloat("_WorkflowMode", 0f);
            material.EnableKeyword("_SPECULAR_SETUP");
            material.SetTexture("_SpecGlossMap", specMap);
            material.SetColor("_SpecColor", Color.white);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_Metallic", 0f);
            material.SetTexture("_DetailAlbedoMap", weaveMap);
            material.SetTextureScale("_DetailAlbedoMap", new Vector2(weave, weave));
            material.SetFloat("_DetailAlbedoMapScale", 1f);
            material.SetTexture("_DetailNormalMap", weaveBump);
            material.SetFloat("_DetailNormalMapScale", 1f);
            material.EnableKeyword("_DETAIL_MULX2");
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.enableInstancing = true;
            string path = OutputFolder + "/" + name + ".mat";
            Save(material, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static Texture2D LoadTexture(string path, Import kind)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                bool normal = kind == Import.Normal;
                bool srgb = kind == Import.Colour;
                bool changed = importer.maxTextureSize != 1024
                    || (normal && importer.textureType != TextureImporterType.NormalMap)
                    || (!normal && importer.sRGBTexture != srgb);
                importer.maxTextureSize = 1024;
                if (normal)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                }
                else
                {
                    // Detail albedo is linear: the shader doubles it, so 0.5 leaves the colour alone.
                    importer.sRGBTexture = srgb;
                }

                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Same rig as the peasant: copy its humanoid mapping and its material remaps, add the robe's own.
        private static string ConfigureBody(string sex, Material robe, Material mantle)
        {
            string path = BodyFolder + "Cultist_" + sex + ".fbx";
            var source = AssetImporter.GetAtPath(PeasantFolder + "Peasant_" + sex + ".fbx") as ModelImporter;
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (source == null || importer == null)
            {
                return "missing " + path;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = source.humanDescription;
            importer.bakeAxisConversion = source.bakeAxisConversion;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.materialImportMode = source.materialImportMode;
            foreach (var remap in source.GetExternalObjectMap())
            {
                if (remap.Key.type == typeof(Material))
                {
                    importer.AddRemap(remap.Key, remap.Value);
                }
            }

            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "MI_CultistRobe"), robe);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "MI_CultistMantle"), mantle);
            importer.SaveAndReimport();

            Avatar avatar = null;
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                avatar = asset as Avatar ?? avatar;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            int triangles = 0;
            foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                triangles += renderer.sharedMesh.triangles.Length / 3;
            }

            float height = 0f;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                foreach (SkinnedMeshRenderer renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    height = Mathf.Max(height, renderer.bounds.max.y);
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            return $"Cultist_{sex}: avatar {(avatar != null && avatar.isValid && avatar.isHuman ? "humanoid" : "INVALID")}, {triangles} triangles in all parts, {height:F2} m tall";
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
                existing.shader = material.shader;
                existing.CopyPropertiesFromMaterial(material);
                existing.shaderKeywords = material.shaderKeywords;
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(material);
                return;
            }

            AssetDatabase.CreateAsset(material, path);
        }
    }
}
