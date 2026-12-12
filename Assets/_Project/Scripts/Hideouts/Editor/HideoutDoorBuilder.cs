using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Hideouts.Editor
{
    /// <summary>Puts the Blender door on the crate wood scan and saves it where the game loads it.</summary>
    public static class HideoutDoorBuilder
    {
        private const string ModelPath = "Assets/_Project/Models/Props/hideout_door/hideout_door.fbx";
        private const string WoodPath = "Assets/_Project/Materials/Props/M_Prop_wooden_crate_01.mat";
        private const string PrefabPath = "Assets/_Project/Resources/Hideouts/HideoutDoor.prefab";

        [MenuItem("Tools/Labyrinth/Build Hideout Door")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var wood = AssetDatabase.LoadAssetAtPath<Material>(WoodPath);
            if (model == null || wood == null)
            {
                Debug.LogError("[Hideouts] Door model or wood material is missing.");
                return;
            }

            GameObject instance = Object.Instantiate(model);
            instance.name = "HideoutDoor";
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = wood;
            }

            string folder = "Assets/_Project/Resources/Hideouts";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Resources", "Hideouts");
            }

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            Debug.Log("[Hideouts] Saved " + PrefabPath);
        }
    }
}
