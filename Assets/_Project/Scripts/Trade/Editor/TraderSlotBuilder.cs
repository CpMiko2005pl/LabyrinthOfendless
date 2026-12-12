#if UNITY_EDITOR
using LabyrinthOfEndless.Core;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Trade.Editor
{
    /// <summary>
    /// Puts the Blender slot (Tools/blender/props/wall_slot.py) on the Rock064 rubble scan and
    /// the charred scan, adds its colliders and saves it where the game loads it. The root's +Z
    /// points out of the wall, into the corridor.
    /// </summary>
    public static class TraderSlotBuilder
    {
        private const string ModelPath = "Assets/_Project/Models/Props/wall_slot/wall_slot.fbx";
        private const string StonePath = "Assets/_Project/Materials/Props/M_Prop_Rubble.mat";
        private const string VoidPath = "Assets/_Project/Materials/Props/M_Prop_Charred.mat";
        private const string Folder = "Assets/_Project/Resources/Trade";

        [MenuItem("Tools/Labyrinth/Trade/Build Trader Slot")]
        public static void Build()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var stone = AssetDatabase.LoadAssetAtPath<Material>(StonePath);
            var dark = AssetDatabase.LoadAssetAtPath<Material>(VoidPath);
            if (model == null || stone == null || dark == null)
            {
                Debug.LogError("[Trade] The slot model or its scan materials are missing.");
                return;
            }

            // The rubble scan as it is reads lighter than the maze walls and the surround looks
            // stuck on; a darker, mossier copy sits in with them.
            const string SlotStonePath = "Assets/_Project/Materials/Props/M_Prop_TraderSlot.mat";
            var slotStone = AssetDatabase.LoadAssetAtPath<Material>(SlotStonePath);
            if (slotStone == null)
            {
                slotStone = new Material(stone);
                AssetDatabase.CreateAsset(slotStone, SlotStonePath);
            }
            else
            {
                slotStone.CopyPropertiesFromMaterial(stone);
            }

            if (slotStone.HasProperty("_Tint"))
            {
                slotStone.SetColor("_Tint", stone.GetColor("_Tint") * 0.62f);
            }

            if (slotStone.HasProperty("_MossAmount"))
            {
                slotStone.SetFloat("_MossAmount", 1.35f);
            }

            EditorUtility.SetDirty(slotStone);
            stone = slotStone;

            var root = new GameObject("TraderSlot");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = "Model";
            instance.transform.SetParent(root.transform, false);

            Bounds bounds = default;
            bool first = true;
            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool hole = renderer.name.StartsWith("Void");
                renderer.sharedMaterial = hole ? dark : stone;
                renderer.shadowCastingMode = hole ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.gameObject.layer = GameLayers.Prop;
                if (!hole)
                {
                    if (first)
                    {
                        bounds = renderer.bounds;
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }
            }

            // The surround must stand out of the wall along +Z.
            if (bounds.center.z < 0f)
            {
                instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * instance.transform.localRotation;
                bounds.center = new Vector3(-bounds.center.x, bounds.center.y, -bounds.center.z);
            }

            // Solid where the stone is, so nobody walks into it; the opening itself is a
            // trigger on the interactable layer, for the look ray.
            var solid = new GameObject("Collider", typeof(BoxCollider));
            solid.layer = GameLayers.Prop;
            solid.transform.SetParent(root.transform, false);
            var box = solid.GetComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;

            var opening = new GameObject("Opening", typeof(BoxCollider));
            opening.layer = GameLayers.Interactable;
            opening.transform.SetParent(root.transform, false);
            var trigger = opening.GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 1.15f, bounds.size.z + 0.05f);
            trigger.size = new Vector3(0.9f, 0.7f, 0.3f);

            // Someone keeps a small fire behind the wall: a faint warm glow deep in the opening,
            // enough to find the slot at night, never enough to show who is there.
            var glow = new GameObject("Glow", typeof(Light));
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.24f, 0.17f);
            var light = glow.GetComponent<Light>();
            light.type = LightType.Point;
            light.range = 1.6f;
            light.intensity = 0.16f;
            light.color = new Color(1f, 0.52f, 0.26f);
            light.shadows = LightShadows.None;

            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Resources", "Trade");
            }

            PrefabUtility.SaveAsPrefabAsset(root, Folder + "/TraderSlot.prefab");
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trade] Saved {Folder}/TraderSlot.prefab (surround {bounds.size.x:0.00} × {bounds.size.y:0.00} m, {bounds.size.z:0.00} m deep)");
        }
    }
}
#endif
