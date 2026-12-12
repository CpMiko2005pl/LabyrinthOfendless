using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LabyrinthOfEndless.Captives.Editor
{
    /// <summary>
    /// Builds what the cages need: the import of Models/Props/captive_cage (from
    /// Tools/blender/props/cage.py -- captive), the prisoner's animator from clips of the
    /// Universal Animation Library (already imported for the enemies by EnemyAssetBuilder), and
    /// Resources/Captives/CaptiveResources.asset tying them to the props' rusty iron and wet wood.
    /// </summary>
    public static class CaptiveAssetBuilder
    {
        private const string ModelPath = "Assets/_Project/Models/Props/captive_cage/captive_cage.fbx";
        private const string IronPath = "Assets/_Project/Materials/Props/M_Prop_rusty_iron.mat";
        private const string DarkIronPath = "Assets/_Project/Materials/Props/M_Prop_rusty_iron_dark.mat";

        // The shared rusty iron reads too red and bright on the cage bars; the cage gets its own
        // darker brown-orange variant (same textures, darker tint, less saturation).
        private static readonly Color DarkIronTint = new Color(0.20f, 0.115f, 0.07f, 1f);
        private const float DarkIronSaturation = 0.5f;
        private const string WoodPath = "Assets/_Project/Materials/Props/M_Prop_wet_wood.mat";
        private const string AnimationFolder = "Assets/_Project/Animations/Captives";
        private const string ControllerPath = AnimationFolder + "/Captive.controller";
        private const string ResourcesFolder = "Assets/_Project/Resources/Captives";
        private const string ResourcesPath = ResourcesFolder + "/CaptiveResources.asset";
        private const string Library1 = "Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary/UAL1_Standard.fbx";
        private const string Library2 = "Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary2/UAL2_Standard.fbx";

        // Feet speeds of the locomotion clips, m/s, as the enemies' animator has them.
        private const float WalkClipSpeed = 1f;
        private const float JogClipSpeed = 4f;
        private const float SprintClipSpeed = 6.5f;

        [MenuItem("Tools/Labyrinth/Captives/Build Captive Assets")]
        public static string Build()
        {
            var log = new StringBuilder();
            ConfigureModel(log);
            Mesh[] meshes = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Mesh>().ToArray();
            Mesh cage = meshes.FirstOrDefault(m => m.name == "captive_cage");
            Mesh door = meshes.FirstOrDefault(m => m.name == "captive_door");
            Mesh padlock = meshes.FirstOrDefault(m => m.name == "captive_lock");
            var iron = DarkIron(log);
            var wood = AssetDatabase.LoadAssetAtPath<Material>(WoodPath);
            if (cage == null || door == null || padlock == null || iron == null || wood == null)
            {
                return "Missing: " + (cage == null ? "cage mesh " : "") + (door == null ? "door mesh " : "") + (padlock == null ? "lock mesh " : "")
                    + (iron == null ? IronPath + " " : "") + (wood == null ? WoodPath : "");
            }

            log.AppendLine($"Meshes: cage {cage.triangles.Length / 3} tris in {cage.subMeshCount} parts, door {door.triangles.Length / 3}, lock {padlock.triangles.Length / 3}");
            AnimatorController controller = BuildController(log);

            EnsureFolder(ResourcesFolder);
            var resources = AssetDatabase.LoadAssetAtPath<CaptiveResources>(ResourcesPath);
            if (resources == null)
            {
                resources = ScriptableObject.CreateInstance<CaptiveResources>();
                AssetDatabase.CreateAsset(resources, ResourcesPath);
            }

            resources.Cage = cage;
            resources.CageMaterials = new[] { iron, wood };
            resources.Door = door;
            resources.Padlock = padlock;
            resources.Iron = iron;
            resources.PrisonerController = controller;
            EditorUtility.SetDirty(resources);
            AssetDatabase.SaveAssets();
            log.AppendLine("Wrote " + ResourcesPath + (resources.IsComplete ? " (complete)" : " (INCOMPLETE)"));
            return log.ToString();
        }

        /// <summary>The cage's own rusty iron: the shared prop material with a darker brown-orange tint.</summary>
        private static Material DarkIron(StringBuilder log)
        {
            Material source = AssetDatabase.LoadAssetAtPath<Material>(IronPath);
            if (source == null)
            {
                return null;
            }

            Material dark = AssetDatabase.LoadAssetAtPath<Material>(DarkIronPath);
            if (dark == null)
            {
                dark = new Material(source) { name = "M_Prop_rusty_iron_dark" };
                AssetDatabase.CreateAsset(dark, DarkIronPath);
                log.AppendLine("Created " + DarkIronPath);
            }

            if (dark.HasProperty("_Tint"))
            {
                dark.SetColor("_Tint", DarkIronTint);
            }

            if (dark.HasProperty("_Saturation"))
            {
                dark.SetFloat("_Saturation", DarkIronSaturation);
            }

            EditorUtility.SetDirty(dark);
            return dark;
        }

        private static void ConfigureModel(StringBuilder log)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            if (importer == null)
            {
                log.AppendLine("No importer for " + ModelPath);
                return;
            }

            bool changed = importer.materialImportMode != ModelImporterMaterialImportMode.None
                || importer.animationType != ModelImporterAnimationType.None
                || importer.importAnimation || importer.importCameras || importer.importLights || importer.isReadable;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            if (changed)
            {
                importer.SaveAndReimport();
            }

            log.AppendLine(Path.GetFileName(ModelPath) + (changed ? ": reimported" : ": unchanged"));
        }

        private static AnimatorController BuildController(StringBuilder log)
        {
            EnsureFolder(AnimationFolder);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            Clear(controller);
            controller.AddParameter(CaptiveAnimator.SpeedParameter, AnimatorControllerParameterType.Float);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState locomotion = controller.CreateBlendTreeInController(CaptiveAnimator.Locomotion, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = CaptiveAnimator.SpeedParameter;
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("Idle_Loop"), 0f);
            tree.AddChild(Clip("Walk_Loop"), WalkClipSpeed);
            tree.AddChild(Clip("Jog_Fwd_Loop"), JogClipSpeed);
            tree.AddChild(Clip("Sprint_Loop"), SprintClipSpeed);
            machine.defaultState = locomotion;

            AnimatorState crouched = AddState(machine, CaptiveAnimator.Crouched, new Vector3(300f, 0f, 0f));
            AnimatorState atBars = AddState(machine, CaptiveAnimator.AtBars, new Vector3(300f, 70f, 0f));
            AnimatorState call = AddState(machine, CaptiveAnimator.Call, new Vector3(550f, 70f, 0f));
            Return(call, atBars, 0.92f, 0.3f);
            Return(AddState(machine, CaptiveAnimator.Throw, new Vector3(300f, 150f, 0f)), locomotion, 0.9f, 0.2f);
            Return(AddState(machine, CaptiveAnimator.Grab, new Vector3(300f, 220f, 0f)), locomotion, 0.9f, 0.2f);
            log.AppendLine($"Controller {ControllerPath}: locomotion, {crouched.motion.name}, {atBars.motion.name}, {call.motion.name}, throw, grab");
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorState AddState(AnimatorStateMachine machine, string name, Vector3 position)
        {
            string clip = CaptiveAnimator.Clips.First(c => c.state == name).clip;
            AnimatorState state = machine.AddState(name, position);
            state.motion = Clip(clip);
            return state;
        }

        private static void Return(AnimatorState from, AnimatorState to, float exitTime, float fade)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = exitTime;
            transition.hasFixedDuration = true;
            transition.duration = fade;
        }

        // Empties the controller in place, so its GUID and the resources' reference survive a rebuild.
        private static void Clear(AnimatorController controller)
        {
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in machine.states)
            {
                machine.RemoveState(child.state);
            }

            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
            {
                if (asset is BlendTree)
                {
                    AssetDatabase.RemoveObjectFromAsset(asset);
                    Object.DestroyImmediate(asset, true);
                }
            }

            while (controller.parameters.Length > 0)
            {
                controller.RemoveParameter(0);
            }
        }

        private static AnimationClip Clip(string name)
        {
            foreach (string path in new[] { Library1, Library2 })
            {
                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
                if (clip != null)
                {
                    return clip;
                }
            }

            throw new System.InvalidOperationException("No animation clip named " + name);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
