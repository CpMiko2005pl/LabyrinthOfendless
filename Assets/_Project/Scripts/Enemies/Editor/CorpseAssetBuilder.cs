using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies.Editor
{
    /// <summary>
    /// The ravens over the bodies: imports the CC0 raven (Tools/blender/creatures/raven.py) with its
    /// flight loop as a legacy clip, makes its URP Lit material and fills
    /// Resources/Enemies/CorpseResources with the model and the crow sounds. Safe to run again.
    /// </summary>
    public static class CorpseAssetBuilder
    {
        private const string Folder = "Assets/_Project/Resources/Crows";
        private const string ModelPath = Folder + "/raven.fbx";
        private const string TexturePath = Folder + "/raven.png";
        private const string MaterialPath = Folder + "/M_Raven.mat";
        private const string AssetPath = "Assets/_Project/Resources/" + CorpseResources.ResourcePath + ".asset";
        private const string AudioFolder = "Assets/_Project/Audio/Creatures/";

        [MenuItem("Tools/Labyrinth/Enemies/Build Corpse Assets")]
        public static void Build()
        {
            var report = new StringBuilder("[Corpses] ");
            if (AssetImporter.GetAtPath(ModelPath) is ModelImporter model)
            {
                bool changed = model.animationType != ModelImporterAnimationType.Legacy || model.importCameras || model.importLights
                    || model.materialImportMode != ModelImporterMaterialImportMode.None;
                model.animationType = ModelImporterAnimationType.Legacy;
                model.importCameras = false;
                model.importLights = false;
                model.materialImportMode = ModelImporterMaterialImportMode.None;
                ModelImporterClipAnimation[] clips = model.clipAnimations.Length > 0 ? model.clipAnimations : model.defaultClipAnimations;
                for (int i = 0; i < clips.Length; i++)
                {
                    if (clips[i].wrapMode != WrapMode.Loop || !clips[i].loopTime)
                    {
                        clips[i].wrapMode = WrapMode.Loop;
                        clips[i].loopTime = true;
                        changed = true;
                    }
                }

                model.clipAnimations = clips;
                if (changed)
                {
                    model.SaveAndReimport();
                }

                report.Append("model ok (").Append(clips.Length).Append(" clip), ");
            }
            else
            {
                report.Append("no model at ").Append(ModelPath).Append(", ");
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            material.SetColor("_BaseColor", Color.white);
            // Feathers: matte with a faint sheen.
            material.SetFloat("_Smoothness", 0.28f);
            material.SetFloat("_Metallic", 0f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            var resources = AssetDatabase.LoadAssetAtPath<CorpseResources>(AssetPath);
            if (resources == null)
            {
                resources = ScriptableObject.CreateInstance<CorpseResources>();
                AssetDatabase.CreateAsset(resources, AssetPath);
            }

            resources.Raven = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            resources.RavenMaterial = material;
            // The raven's beak points along -Z (its tail bones run toward +Z).
            resources.ModelYaw = 180f;
            var caws = new List<AudioClip>();
            foreach (string name in new[] { "crow_caw_01.mp3", "crow_caw_02.mp3", "crow_caw_03.mp3", "crow_caw_04.mp3", "crow_caw_05.ogg", "crow_caw_06.wav" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + name);
                if (clip != null) caws.Add(clip);
            }

            resources.Caws = caws.ToArray();
            resources.Flock = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "crow_flock_02.ogg");
            EditorUtility.SetDirty(resources);
            AssetDatabase.SaveAssets();

            report.Append("material ok, caws ").Append(caws.Count).Append(", flock ").Append(resources.Flock != null ? "ok" : "missing");
            Debug.Log(report.ToString());
        }
    }
}
