using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Weapons.Editor
{
    /// <summary>
    /// Imports the player's arms (Tools/blender/hands) and builds what they need: clips, the animator
    /// controller with one layer per pose, two URP Lit materials. <see cref="PistolAssetBuilder"/>
    /// hangs the result under the pistol. Safe to run again.
    /// </summary>
    internal static class PistolHandsBuilder
    {
        public const string ModelPath = "Assets/_Project/Models/Weapons/Hands/PlayerArms.fbx";
        public const string ControllerPath = "Assets/_Project/Animations/Weapons/PlayerArms.controller";
        private const string TriggerMaskPath = "Assets/_Project/Animations/Weapons/PlayerArmsTrigger.mask";
        private const string TextureFolder = "Assets/_Project/Textures/Weapons/Hands/";
        private const string MaterialFolder = "Assets/_Project/Materials/Weapons/";

        /// <summary>Puts the arms under <paramref name="pistolRoot"/>; does nothing while the model is missing.</summary>
        public static void AddTo(GameObject pistolRoot, StringBuilder log)
        {
            if (!File.Exists(ModelPath))
            {
                log.AppendLine("hands: no " + ModelPath + ", the pistol stays without them");
                return;
            }

            ConfigureModel();
            Material skin = BuildMaterial("Hands", 1f);
            Material cloth = BuildMaterial("Sleeves", 1f);
            AnimatorController controller = BuildController(log);

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var arms = (GameObject)PrefabUtility.InstantiatePrefab(source, pistolRoot.scene);
            PrefabUtility.UnpackPrefabInstance(arms, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            arms.name = "Hands";
            arms.transform.SetParent(pistolRoot.transform, false);

            // The FBX comes in facing backwards: the pistol looks along +Z.
            arms.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            foreach (SkinnedMeshRenderer renderer in arms.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.sharedMaterials = new[] { renderer.name == "Skin" ? skin : cloth };
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.quality = SkinQuality.Bone4;

                // Always in front of the camera; the bind pose says nothing about where the arms are.
                renderer.updateWhenOffscreen = false;
                renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 3f);
                log.AppendLine($"hands: {renderer.name}, {renderer.sharedMesh.triangles.Length / 3} triangles");
            }

            var animator = arms.GetComponent<Animator>();
            if (animator == null)
            {
                animator = arms.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Transform bone = arms.GetComponentsInChildren<Transform>(true).First(t => t.name == PistolHands.MagazineBone);
            arms.AddComponent<PistolHands>().Configure(animator, bone);
        }

        private static void ConfigureModel()
        {
            AssetDatabase.ImportAsset(ModelPath);
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            importer.bakeAxisConversion = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.isReadable = false;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.importAnimation = true;
            importer.resampleCurves = true;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            importer.animationRotationError = 0.05f;
            importer.animationPositionError = 0.02f;
            importer.animationScaleError = 0.5f;
            importer.clipAnimations = importer.defaultClipAnimations.Select(clip =>
            {
                clip.name = ShortName(clip.takeName);
                clip.loopTime = false;
                return clip;
            }).ToArray();
            importer.SaveAndReimport();
        }

        // Blender names a take "Arms|Reload".
        private static string ShortName(string take)
        {
            return take.Substring(take.LastIndexOf('|') + 1);
        }

        private static Material BuildMaterial(string prefix, float normalScale)
        {
            ConfigureTexture(TextureFolder + prefix + "_Albedo.jpg", importer => importer.sRGBTexture = true);
            ConfigureTexture(TextureFolder + prefix + "_Normal.png", importer => importer.textureType = TextureImporterType.NormalMap);
            ConfigureTexture(TextureFolder + prefix + "_Mask.png", importer =>
            {
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
            });

            string path = MaterialFolder + "Player" + prefix + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + prefix + "_Albedo.jpg");
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + prefix + "_Mask.png");
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_MainTex", albedo);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + prefix + "_Normal.png"));
            material.SetFloat("_BumpScale", normalScale);
            material.EnableKeyword("_NORMALMAP");

            // One map for both: occlusion in green, smoothness in alpha, no metal.
            material.SetTexture("_MetallicGlossMap", mask);
            material.SetFloat("_Smoothness", 1f);
            material.SetFloat("_SmoothnessTextureChannel", 0f);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetTexture("_OcclusionMap", mask);
            material.SetFloat("_OcclusionStrength", 1f);
            material.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ConfigureTexture(string path, System.Action<TextureImporter> configure)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            configure(importer);
            importer.maxTextureSize = 2048;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
        }

        private static AnimatorController BuildController(StringBuilder log)
        {
            Dictionary<string, AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
                .OfType<AnimationClip>().Where(clip => !clip.name.StartsWith("__preview")).ToDictionary(clip => clip.name);
            log.AppendLine("hands: clips " + string.Join(", ", clips.Values.Select(clip => $"{clip.name} {clip.length:F2} s")));

            PistolAssetBuilder.EnsureFolder(Path.GetDirectoryName(ControllerPath).Replace('\\', '/'));
            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(PistolHands.AimParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(PistolHands.ReloadTimeParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(PistolHands.ReloadEmptyParameter, AnimatorControllerParameterType.Float);

            AnimatorState hold = controller.CreateBlendTreeInController("Hold", out BlendTree tree, 0);
            FillTree(tree, PistolHands.AimParameter, clips["Hold"], clips["Aim"]);
            hold.writeDefaultValues = true;

            foreach (string layer in PistolHands.Layers)
            {
                controller.AddLayer(layer);
                int index = controller.layers.Length - 1;
                if (layer == "Reload")
                {
                    AnimatorState reload = controller.CreateBlendTreeInController(layer, out BlendTree reloads, index);
                    FillTree(reloads, PistolHands.ReloadEmptyParameter, clips["Reload"], clips["ReloadEmpty"]);
                    reload.timeParameterActive = true;
                    reload.timeParameter = PistolHands.ReloadTimeParameter;
                }
                else
                {
                    controller.layers[index].stateMachine.AddState(layer).motion = clips[layer];
                }
            }

            // The trigger finger moves on its own, whatever the arms are doing.
            AnimatorControllerLayer[] layers = controller.layers;
            layers[layers.Length - 1].avatarMask = BuildTriggerMask();
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void FillTree(BlendTree tree, string parameter, AnimationClip atZero, AnimationClip atOne)
        {
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = parameter;
            tree.useAutomaticThresholds = false;
            tree.AddChild(atZero, 0f);
            tree.AddChild(atOne, 1f);
        }

        private static AvatarMask BuildTriggerMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(TriggerMaskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, TriggerMaskPath);
            }

            Transform root = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath).transform;
            Transform[] bones = root.GetComponentsInChildren<Transform>(true);
            mask.transformCount = bones.Length;
            for (int i = 0; i < bones.Length; i++)
            {
                mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(bones[i], root));
                mask.SetTransformActive(i, bones[i].name.StartsWith("index_") && bones[i].name.EndsWith("_r"));
            }

            EditorUtility.SetDirty(mask);
            return mask;
        }
    }
}
