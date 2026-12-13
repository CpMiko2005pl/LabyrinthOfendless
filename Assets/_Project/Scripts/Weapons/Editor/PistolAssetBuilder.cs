using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace LabyrinthOfEndless.Weapons.Editor
{
    /// <summary>
    /// Turns the CC0 pistol (Models/Weapons/Pistol_Umplix, texture set 2: dark, worn metal) into
    /// game assets: import settings, a packed metallic/smoothness map, a URP Lit material, the
    /// view model prefab with muzzle and sight markers, and the pistol config with its sounds.
    /// Safe to run again; it overwrites what it made before.
    /// </summary>
    public static class PistolAssetBuilder
    {
        private const string ModelFolder = "Assets/_Project/Models/Weapons/Pistol_Umplix";
        private const string TexturePrefix = ModelFolder + "/Textures/Pistol_2/Pistol_2_";
        private const string TextureFolder = "Assets/_Project/Textures/Weapons";
        private const string MaterialFolder = "Assets/_Project/Materials/Weapons";
        private const string ResourcesFolder = "Assets/_Project/Resources/Weapons";
        private const string AudioFolder = "Assets/_Project/Audio";
        private const string MaskPath = TextureFolder + "/Pistol_MetallicSmoothness.png";
        private const string MaterialPath = MaterialFolder + "/Pistol.mat";
        private const string PrefabPath = ResourcesFolder + "/PistolViewModel.prefab";
        private const string ConfigPath = ResourcesFolder + "/PistolConfig.asset";
        private const int TextureSize = 1024;

        [MenuItem("Tools/Labyrinth/Weapons/Build Pistol Assets")]
        public static string Build()
        {
            var log = new StringBuilder();
            EnsureFolder(TextureFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(ResourcesFolder);

            ConfigureTexture(TexturePrefix + "Albedo.png", importer => importer.sRGBTexture = true);
            ConfigureTexture(TexturePrefix + "Normal.png", importer => importer.textureType = TextureImporterType.NormalMap);
            ConfigureTexture(TexturePrefix + "AO.png", importer => importer.sRGBTexture = false);

            Texture2D mask = BuildMetallicSmoothness();
            Material material = BuildMaterial(mask);
            GameObject prefab = BuildViewModelPrefab(material, log);
            BuildConfig(prefab, log);

            AssetDatabase.SaveAssets();
            Debug.Log("[Pistol] Assets built.\n" + log);
            return log.ToString();
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void ConfigureTexture(string path, System.Action<TextureImporter> configure)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            configure(importer);
            importer.maxTextureSize = TextureSize;
            importer.SaveAndReimport();
        }

        // URP Lit reads metallic from red and smoothness from alpha of one map.
        private static Texture2D BuildMetallicSmoothness()
        {
            Texture2D metal = LoadPixels(TexturePrefix + "Metalness.png");
            Texture2D rough = LoadPixels(TexturePrefix + "Roughness.png");
            Color32[] metalPixels = metal.GetPixels32();
            Color32[] roughPixels = rough.GetPixels32();
            var packed = new Texture2D(metal.width, metal.height, TextureFormat.RGBA32, false);
            var pixels = new Color32[metalPixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte m = metalPixels[i].r;
                pixels[i] = new Color32(m, m, m, (byte)(255 - roughPixels[i].r));
            }

            packed.SetPixels32(pixels);
            File.WriteAllBytes(MaskPath, packed.EncodeToPNG());
            Object.DestroyImmediate(metal);
            Object.DestroyImmediate(rough);
            Object.DestroyImmediate(packed);

            AssetDatabase.ImportAsset(MaskPath, ImportAssetOptions.ForceUpdate);
            ConfigureTexture(MaskPath, importer =>
            {
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
            });
            return AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath);
        }

        private static Texture2D LoadPixels(string path)
        {
            var texture = new Texture2D(2, 2);
            texture.LoadImage(File.ReadAllBytes(path));
            return texture;
        }

        private static Material BuildMaterial(Texture2D mask)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePrefix + "Albedo.png");
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_MainTex", albedo);
            material.SetColor("_BaseColor", new Color(0.75f, 0.75f, 0.77f));

            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePrefix + "Normal.png"));
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");

            material.SetTexture("_MetallicGlossMap", mask);
            material.SetFloat("_Smoothness", 0.8f);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");

            material.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePrefix + "AO.png"));
            material.SetFloat("_OcclusionStrength", 1f);
            material.EnableKeyword("_OCCLUSIONMAP");

            EditorUtility.SetDirty(material);
            return material;
        }

        // Built in a preview scene, so the open scene is never touched.
        private static GameObject BuildViewModelPrefab(Material material, StringBuilder log)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(PistolViewModel.ObjectName);
                SceneManager.MoveGameObjectToScene(root, preview);

                var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/Pistol_Frame.fbx");
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source, preview);
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.name = "Model";
                model.transform.SetParent(root.transform, false);

                // The model's muzzle points along -X; the view model looks along +Z.
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = new Material[renderer.sharedMaterials.Length];
                    for (int i = 0; i < materials.Length; i++)
                    {
                        materials[i] = material;
                    }

                    renderer.sharedMaterials = materials;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }

                Bounds barrel = BoundsInRoot(root.transform, FindChild(model.transform, "Pistol_Barrel"));
                Bounds slide = BoundsInRoot(root.transform, FindChild(model.transform, "Pistol_Slide"));
                AddMarker(root.transform, "Muzzle", new Vector3(barrel.center.x, barrel.center.y, barrel.max.z));
                AddMarker(root.transform, "Sight", new Vector3(slide.center.x, slide.max.y, slide.min.z + 0.012f));
                log.AppendLine($"prefab: muzzle at {barrel.max.z:F3} m ahead of the grip, sight {slide.max.y:F3} m above it");

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return prefab;
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static Transform FindChild(Transform root, string childName)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == childName)
                {
                    return child;
                }
            }

            throw new System.InvalidOperationException($"The pistol model has no part named {childName}.");
        }

        private static Bounds BoundsInRoot(Transform root, Transform part)
        {
            Bounds local = part.GetComponent<MeshFilter>().sharedMesh.bounds;
            var bounds = new Bounds(root.InverseTransformPoint(part.TransformPoint(local.center)), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? local.min.x : local.max.x,
                    (i & 2) == 0 ? local.min.y : local.max.y,
                    (i & 4) == 0 ? local.min.z : local.max.z);
                bounds.Encapsulate(root.InverseTransformPoint(part.TransformPoint(corner)));
            }

            return bounds;
        }

        private static void AddMarker(Transform root, string markerName, Vector3 localPosition)
        {
            var marker = new GameObject(markerName);
            marker.transform.SetParent(root, false);
            marker.transform.localPosition = localPosition;
        }

        private static void BuildConfig(GameObject prefab, StringBuilder log)
        {
            var config = AssetDatabase.LoadAssetAtPath<PistolConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<PistolConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }

            var serialized = new SerializedObject(config);
            serialized.FindProperty("_viewModelPrefab").objectReferenceValue = prefab;
            SetClips(serialized, "_shotClips", SingleSounds(log, "pistol_gunshot_01", "pistol_gunshot_02", "pistol_gunshot_03", "pistol_gunshot_04", "pistol_gunshot_05"));
            SetClips(serialized, "_dryFireClips", SingleSounds(log, "pistol_dry_fire_01", "pistol_dry_fire_02", "pistol_dry_fire_03"));
            SetClips(serialized, "_meleeHitClips", SingleSounds(log, "melee_punch_01", "melee_punch_02", "melee_punch_03", "melee_punch_04", "melee_punch_05"));
            SetTimedClip(serialized, "_magazineOutClip", "_magazineOutLeadIn", "pistol_mag_out_01", log);
            SetTimedClip(serialized, "_magazineInClip", "_magazineInLeadIn", "pistol_mag_in_01", log);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
        }

        private static AudioClip FindClip(string clipName)
        {
            foreach (string guid in AssetDatabase.FindAssets(clipName + " t:AudioClip", new[] { AudioFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == clipName)
                {
                    return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
            }

            return null;
        }

        // Keeps clips that hold one sound starting right away; some files hold several shots in a row.
        private static List<AudioClip> SingleSounds(StringBuilder log, params string[] clipNames)
        {
            var kept = new List<AudioClip>();
            foreach (string clipName in clipNames)
            {
                AudioClip clip = FindClip(clipName);
                List<float> starts = clip != null ? AudioClipBursts.Starts(clip) : null;
                bool single = starts != null && starts.Count == 1 && starts[0] < 0.1f;
                if (single)
                {
                    kept.Add(clip);
                }

                log.AppendLine($"{clipName}: {(clip == null ? "missing" : starts == null ? "unreadable" : $"sounds at {string.Join(", ", starts.ConvertAll(s => s.ToString("F2")))} s")} -> {(single ? "used" : "skipped")}");
            }

            return kept;
        }

        private static void SetClips(SerializedObject serialized, string propertyName, List<AudioClip> clips)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            property.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            }
        }

        private static void SetTimedClip(SerializedObject serialized, string clipProperty, string leadInProperty, string clipName, StringBuilder log)
        {
            AudioClip clip = FindClip(clipName);
            List<float> starts = clip != null ? AudioClipBursts.Starts(clip) : null;
            float leadIn = starts != null && starts.Count > 0 ? starts[0] : 0f;
            serialized.FindProperty(clipProperty).objectReferenceValue = clip;
            serialized.FindProperty(leadInProperty).floatValue = leadIn;
            log.AppendLine($"{clipName}: {(clip == null ? "missing" : $"sound starts after {leadIn:F2} s of silence")}");
        }
    }
}
