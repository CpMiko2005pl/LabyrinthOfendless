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
            // enough to find the slot at night, never enough to show who is there. It hangs under the
            // lintel near the front, so the hand that comes out is lit from above, not only outlined.
            var glow = new GameObject("Glow", typeof(Light));
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, 1.26f, 0.29f);
            var light = glow.GetComponent<Light>();
            light.type = LightType.Point;
            light.range = 1.6f;
            light.intensity = 0.2f;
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
            BuildHand();
        }

        private const string HandModelPath = "Assets/_Project/Models/Props/Generated/trader_hand/trader_hand.fbx";

        // How the generated hand is turned to lie along +Z (elbow at the back, fingers toward the
        // corridor), palm up. Tuned against the model by eye; see the preview shot in the journal.
        public static Vector3 HandEuler = Vector3.zero;

        // The hand's length from the elbow to the finger tips; the model is scaled to it.
        private const float HandLength = 0.55f;

        /// <summary>
        /// The trader's hand from claude13's TRELLIS.2 model, as TraderField loads it
        /// (Resources/Trade/trader_hand): turned by <see cref="HandEuler"/>, scaled to
        /// <see cref="HandLength"/>, elbow at the origin, lowest point of the forearm on y = 0.
        /// Skipped, with a note, while the model is not there yet.
        /// </summary>
        [MenuItem("Tools/Labyrinth/Trade/Build Trader Hand")]
        public static void BuildHandFromMenu()
        {
            Debug.Log(BuildHand());
        }

        public static string BuildHand()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(HandModelPath);
            if (model == null)
            {
                return "[Trade] No hand model yet at " + HandModelPath + "; traders work without one.";
            }

            var root = new GameObject("trader_hand");
            var pivot = new GameObject("Pose");
            pivot.transform.SetParent(root.transform, false);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = "Model";
            instance.transform.SetParent(pivot.transform, false);
            pivot.transform.localRotation = Quaternion.Euler(HandEuler);

            Bounds bounds = default;
            bool first = true;
            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.gameObject.layer = GameLayers.Prop;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (!renderer.name.EndsWith("_LOD0") && instance.GetComponentsInChildren<MeshRenderer>(true).Length > 1)
                {
                    continue;
                }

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

            float scale = bounds.size.z > 0.001f ? HandLength / bounds.size.z : 1f;
            pivot.transform.localScale = Vector3.one * scale;
            pivot.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.min.z) * scale;

            string path = Folder + "/trader_hand.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            string report = $"[Trade] Saved {path}: model {bounds.size.x:0.000} × {bounds.size.y:0.000} × {bounds.size.z:0.000} after the turn, scale {scale:0.000}";
            Debug.Log(report);
            return report;
        }
    }
}
#endif
