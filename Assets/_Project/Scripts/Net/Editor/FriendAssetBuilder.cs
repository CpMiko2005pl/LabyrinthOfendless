using System.Linq;
using LabyrinthOfEndless.Net.Game;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Editor
{
    /// <summary>
    /// Builds what friends are shown with: an animator from clips of the Universal Animation
    /// Library (legs and body on one layer, arms with the pistol on another) and
    /// Resources/Coop/FriendResources.asset. Run again after changing it; the assets keep their GUIDs.
    /// </summary>
    public static class FriendAssetBuilder
    {
        private const string Library = "Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary/UAL1_Standard.fbx";
        private const string Models = "Assets/_Project/Models/Characters/QuaterniusPeasant/";
        private const string AnimationFolder = "Assets/_Project/Animations/Coop";
        private const string ControllerPath = AnimationFolder + "/Friend.controller";
        private const string MaskPath = AnimationFolder + "/FriendArms.mask";
        private const string ResourcesFolder = "Assets/_Project/Resources/Coop";
        private const string ResourcesPath = ResourcesFolder + "/FriendResources.asset";

        [MenuItem("Tools/Labyrinth/Co-op/Build Friend Assets")]
        public static string Build()
        {
            EnsureFolder("Assets/_Project/Animations", "Coop");
            EnsureFolder("Assets/_Project/Resources", "Coop");
            AnimatorController controller = BuildController(BuildMask());

            var resources = AssetDatabase.LoadAssetAtPath<FriendResources>(ResourcesPath);
            if (resources == null)
            {
                resources = ScriptableObject.CreateInstance<FriendResources>();
                AssetDatabase.CreateAsset(resources, ResourcesPath);
            }

            var male = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Peasant_Male.fbx");
            var female = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Peasant_Female.fbx");
            resources.Controller = controller;
            resources.Models = new[] { male, female, male, female };
            resources.Hair = new[] { "Hair_SimpleParted", "Hair_Buns", "Hair_Buzzed", "Hair_Long" };
            EditorUtility.SetDirty(resources);
            AssetDatabase.SaveAssets();
            string[] slots = new[] { male, female }.SelectMany(m => m.GetComponentsInChildren<Renderer>(true))
                .SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct().ToArray();
            return "Friend assets built; material slots: " + string.Join(", ", slots);
        }

        private static AvatarMask BuildMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, MaskPath);
            }

            for (AvatarMaskBodyPart part = 0; part < AvatarMaskBodyPart.LastBodyPart; part++)
            {
                bool arms = part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                    || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers;
                mask.SetHumanoidBodyPartActive(part, arms);
            }

            EditorUtility.SetDirty(mask);
            return mask;
        }

        private static AnimatorController BuildController(AvatarMask arms)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            Clear(controller);
            controller.AddParameter(FriendAnimatorStates.Speed, AnimatorControllerParameterType.Float);

            AnimatorState stand = controller.CreateBlendTreeInController(FriendAnimatorStates.Stand, out BlendTree walking, 0);
            Children(walking, ("Walk_Loop", -1f, -1f), ("Idle_Loop", 0f, 1f), ("Walk_Loop", 1f, 1f), ("Jog_Fwd_Loop", 4f, 1f), ("Sprint_Loop", 6.5f, 1f));
            controller.CreateBlendTreeInController(FriendAnimatorStates.Crouch, out BlendTree crouching, 0);
            Children(crouching, ("Crouch_Fwd_Loop", -1.4f, -1f), ("Crouch_Idle_Loop", 0f, 1f), ("Crouch_Fwd_Loop", 1.4f, 1f));
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            machine.defaultState = stand;
            machine.AddState(FriendAnimatorStates.Down).motion = Clip("Death01");
            machine.AddState(FriendAnimatorStates.Help).motion = Clip("Fixing_Kneeling");

            var layer = new AnimatorControllerLayer
            {
                name = FriendAnimatorStates.ArmsLayer,
                defaultWeight = 1f,
                avatarMask = arms,
                blendingMode = AnimatorLayerBlendingMode.Override,
                stateMachine = new AnimatorStateMachine { name = FriendAnimatorStates.ArmsLayer, hideFlags = HideFlags.HideInHierarchy }
            };
            AssetDatabase.AddObjectToAsset(layer.stateMachine, controller);
            controller.AddLayer(layer);
            AnimatorStateMachine hands = controller.layers[1].stateMachine;
            AnimatorState low = hands.AddState(FriendAnimatorStates.ArmsLow);
            low.motion = Clip("Pistol_Idle_Loop");
            hands.defaultState = low;
            hands.AddState(FriendAnimatorStates.ArmsAim).motion = Clip("Pistol_Aim_Neutral");
            hands.AddState(FriendAnimatorStates.ArmsShoot).motion = Clip("Pistol_Shoot");
            hands.AddState(FriendAnimatorStates.ArmsReload).motion = Clip("Pistol_Reload");
            hands.AddState(FriendAnimatorStates.ArmsBlow).motion = Clip("Punch_Cross");
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void Children(BlendTree tree, params (string clip, float at, float rate)[] entries)
        {
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = FriendAnimatorStates.Speed;
            tree.useAutomaticThresholds = false;
            foreach ((string clip, float at, _) in entries) tree.AddChild(Clip(clip), at);
            ChildMotion[] children = tree.children;
            for (int i = 0; i < children.Length; i++) children[i].timeScale = entries[i].rate;
            tree.children = children;
        }

        private static void Clear(AnimatorController controller)
        {
            while (controller.layers.Length > 1) controller.RemoveLayer(1);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in machine.states) machine.RemoveState(child.state);
            while (controller.parameters.Length > 0) controller.RemoveParameter(0);
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (asset is BlendTree) Object.DestroyImmediate(asset, true);
            }
        }

        private static AnimationClip Clip(string name)
        {
            return AssetDatabase.LoadAllAssetsAtPath(Library).OfType<AnimationClip>().First(c => c.name == name);
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
