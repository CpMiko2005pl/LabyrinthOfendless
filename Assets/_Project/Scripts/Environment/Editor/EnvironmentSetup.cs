using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace LabyrinthOfEndless.Environment.Editor
{
    /// <summary>
    /// Puts into the project what the atmosphere needs and code cannot create at run time:
    /// the fog renderer feature on the PC renderer, the shadow settings of the PC pipeline
    /// asset and the <see cref="EnvironmentResources"/> asset. Safe to run again: it only
    /// changes what differs and reports what it did.
    /// </summary>
    public static class EnvironmentSetup
    {
        public const string MenuItemPath = "Tools/Labyrinth/Environment/Apply Render Setup";
        public const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        public const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";
        public const string ResourcesParent = "Assets/_Project/Resources";
        public const string ResourcesFolderName = "Environment";
        public const string ResourcesAssetPath = ResourcesParent + "/" + ResourcesFolderName + "/" + EnvironmentResources.ResourceName + ".asset";
        public const string NoisePath = "Assets/_Project/Textures/World/T_World_Noise.png";
        public const string GlebiaSkyPath = "Assets/_Project/Materials/World/M_Glebia_Sky.mat";
        public const string FeatureName = "LabyrinthFog";

        // Four cascades to 100 m (DESIGN.md 7.2). The first ends at 7 m, so the corridor
        // the player stands in gets the sharpest map; a 4096 atlas gives each cascade 2048.
        public const float ShadowDistance = 100f;
        public const int ShadowCascades = 4;
        public const int ShadowmapResolution = 4096;
        public static readonly Vector3 CascadeSplit = new Vector3(0.07f, 0.2f, 0.47f);
        public const float CascadeBorder = 0.15f;

        [MenuItem(MenuItemPath, priority = 200)]
        public static void ApplyFromMenu()
        {
            Debug.Log("[Environment] " + Apply());
        }

        /// <summary>Applies the setup and returns a summary of what changed.</summary>
        public static string Apply()
        {
            var report = new StringBuilder();
            Shader fogShader = Shader.Find(EnvironmentResources.FogShaderName);

            ApplyResources(report, fogShader);
            ApplyFogFeature(report, fogShader);
            ApplyShadows(report);

            AssetDatabase.SaveAssets();
            return report.ToString().TrimEnd();
        }

        private static void ApplyResources(StringBuilder report, Shader fogShader)
        {
            if (!AssetDatabase.IsValidFolder(ResourcesParent + "/" + ResourcesFolderName))
            {
                AssetDatabase.CreateFolder(ResourcesParent, ResourcesFolderName);
            }

            EnvironmentResources resources = AssetDatabase.LoadAssetAtPath<EnvironmentResources>(ResourcesAssetPath);
            if (resources == null)
            {
                resources = ScriptableObject.CreateInstance<EnvironmentResources>();
                AssetDatabase.CreateAsset(resources, ResourcesAssetPath);
                report.AppendLine("created " + ResourcesAssetPath);
            }

            Shader sky = Shader.Find(EnvironmentResources.SkyShaderName);
            Shader skyCube = Shader.Find(EnvironmentResources.SkyCubeShaderName);
            Texture2D noise = AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
            Material glebiaSky = AssetDatabase.LoadAssetAtPath<Material>(GlebiaSkyPath);
            if (resources.SkyShader != sky || resources.SkyCubeShader != skyCube || resources.FogShader != fogShader || resources.Noise != noise || resources.GlebiaSky != glebiaSky)
            {
                resources.SkyShader = sky;
                resources.SkyCubeShader = skyCube;
                resources.FogShader = fogShader;
                resources.Noise = noise;
                resources.GlebiaSky = glebiaSky;
                EditorUtility.SetDirty(resources);
                report.AppendLine("resources: sky=" + Name(sky) + " cube=" + Name(skyCube) + " fog=" + Name(fogShader) + " noise=" + Name(noise) + " glebiaSky=" + Name(glebiaSky));
            }
            else
            {
                report.AppendLine("resources: up to date");
            }
        }

        private static void ApplyFogFeature(StringBuilder report, Shader fogShader)
        {
            UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                report.AppendLine("ERROR: no renderer at " + RendererPath);
                return;
            }

            LabyrinthFogFeature feature = null;
            foreach (ScriptableRendererFeature existing in renderer.rendererFeatures)
            {
                if (existing is LabyrinthFogFeature fog)
                {
                    feature = fog;
                    break;
                }
            }

            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<LabyrinthFogFeature>();
                feature.name = FeatureName;
                AssetDatabase.AddObjectToAsset(feature, renderer);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);

                // The renderer keeps its features in a list and their file ids in a parallel one.
                var serialized = new SerializedObject(renderer);
                SerializedProperty features = serialized.FindProperty("m_RendererFeatures");
                SerializedProperty map = serialized.FindProperty("m_RendererFeatureMap");
                int index = features.arraySize;
                features.arraySize = index + 1;
                features.GetArrayElementAtIndex(index).objectReferenceValue = feature;
                map.arraySize = index + 1;
                map.GetArrayElementAtIndex(index).longValue = localId;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                report.AppendLine("added the renderer feature " + FeatureName + " to " + RendererPath);
            }
            else
            {
                report.AppendLine("renderer feature " + FeatureName + ": already on " + RendererPath);
            }

            if (feature.Shader != fogShader)
            {
                feature.Shader = fogShader;
                EditorUtility.SetDirty(feature);
            }

            if (!feature.isActive)
            {
                feature.SetActive(true);
                EditorUtility.SetDirty(feature);
            }

            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
        }

        private static void ApplyShadows(StringBuilder report)
        {
            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                report.AppendLine("ERROR: no pipeline asset at " + PipelinePath);
                return;
            }

            string before = Shadows(pipeline);
            pipeline.shadowDistance = ShadowDistance;
            pipeline.shadowCascadeCount = ShadowCascades;
            pipeline.cascade4Split = CascadeSplit;
            pipeline.cascadeBorder = CascadeBorder;
            pipeline.mainLightShadowmapResolution = ShadowmapResolution;
            string after = Shadows(pipeline);

            if (before != after)
            {
                EditorUtility.SetDirty(pipeline);
                report.AppendLine("shadows of " + PipelinePath + ": " + before + " -> " + after);
            }
            else
            {
                report.AppendLine("shadows: up to date (" + after + ")");
            }
        }

        private static string Shadows(UniversalRenderPipelineAsset pipeline)
        {
            return "distance " + pipeline.shadowDistance + " m, " + pipeline.shadowCascadeCount + " cascades, split "
                + pipeline.cascade4Split.ToString("F3") + ", border " + pipeline.cascadeBorder.ToString("F3")
                + ", map " + pipeline.mainLightShadowmapResolution;
        }

        private static string Name(Object asset)
        {
            return asset != null ? asset.name : "MISSING";
        }
    }
}
