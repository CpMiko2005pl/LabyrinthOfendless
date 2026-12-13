using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Catwalks.Editor
{
    /// <summary>
    /// Writes Resources/Catwalks/CatwalkResources.asset: gpt3's Walk and Break decks, the modules of
    /// Models/Props/Catwalks/Catwalks.fbx (Tools/blender/props/catwalks.py), gpt3's rough wood and
    /// hessian materials, and the UAL clip the climbing hunters move to.
    /// </summary>
    public static class CatwalkAssetBuilder
    {
        private const string ModulesPath = "Assets/_Project/Models/Props/Catwalks/Catwalks.fbx";
        private const string WalkPath = "Assets/_Project/Models/Props/HunterQuarter/Walk.fbx";
        private const string BreakPath = "Assets/_Project/Models/Props/HunterQuarter/Break.fbx";
        private const string WoodPath = "Assets/_Project/Materials/Props/M_Prop_HQ_rough_wood.mat";
        private const string HessianPath = "Assets/_Project/Materials/Props/M_Prop_HQ_hessian_230.mat";
        private const string ClipLibrary = "Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary/UAL1_Standard.fbx";
        private const string ClipLibrary2 = "Assets/_Project/Models/Characters/Animations/UniversalAnimationLibrary2/UAL2_Standard.fbx";
        private const string ClipName = "ClimbUp_1m";
        private const string ResourcesFolder = "Assets/_Project/Resources/Catwalks";
        private const string ResourcesPath = ResourcesFolder + "/CatwalkResources.asset";

        [MenuItem("Tools/Labyrinth/Catwalks/Build Catwalk Assets")]
        public static string Build()
        {
            var log = new StringBuilder();
            ConfigureModules(log);
            var resources = AssetDatabase.LoadAssetAtPath<CatwalkResources>(ResourcesPath);
            if (resources == null)
            {
                EnsureFolder(ResourcesFolder);
                resources = ScriptableObject.CreateInstance<CatwalkResources>();
                AssetDatabase.CreateAsset(resources, ResourcesPath);
            }

            resources.Walk = Lods(WalkPath, "Walk", log);
            resources.Break = Lods(BreakPath, "Break", log);
            resources.Span = Lods(ModulesPath, "CatwalkSpan", log);
            resources.SpanOpen = Lods(ModulesPath, "CatwalkSpanOpen", log);
            resources.Ramp05 = Lods(ModulesPath, "CatwalkRamp05", log);
            resources.Ramp10 = Lods(ModulesPath, "CatwalkRamp10", log);
            resources.Ladder08 = Lods(ModulesPath, "CatwalkLadder08", log);
            resources.Ladder10 = Lods(ModulesPath, "CatwalkLadder10", log);
            resources.Ladder12 = Lods(ModulesPath, "CatwalkLadder12", log);
            resources.Materials = new[]
            {
                AssetDatabase.LoadAssetAtPath<Material>(WoodPath),
                AssetDatabase.LoadAssetAtPath<Material>(HessianPath),
            };
            resources.ClimbClip = new[] { ClipLibrary, ClipLibrary2 }
                .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                .FirstOrDefault(c => c.name == ClipName);
            SetAmbushAudio(resources);
            EditorUtility.SetDirty(resources);
            AssetDatabase.SaveAssets();
            log.AppendLine("climb clip: " + (resources.ClimbClip != null ? resources.ClimbClip.name + " " + resources.ClimbClip.length.ToString("F2") + " s" : "none"));
            log.AppendLine("Wrote " + ResourcesPath + (resources.IsComplete ? " (complete)" : " (INCOMPLETE)"));
            return log.ToString();
        }

        public static void SetAmbushAudio(CatwalkResources resources)
        {
            resources.SetAmbushAudio(
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Barriers/beam_crack_01.ogg"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Weapons/pistol_gunshot_01.wav"));
        }

        private static Mesh[] Lods(string path, string name, StringBuilder log)
        {
            Mesh[] all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
            var lods = new Mesh[3];
            for (int i = 0; i < 3; i++)
            {
                lods[i] = all.FirstOrDefault(m => m.name == name + "_LOD" + i);
            }

            log.AppendLine($"{name}: {string.Join(", ", lods.Select(m => m == null ? "missing" : (m.triangles.Length / 3) + " tris"))}");
            return lods;
        }

        private static void ConfigureModules(StringBuilder log)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModulesPath);
            if (importer == null)
            {
                log.AppendLine("No importer for " + ModulesPath);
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

            log.AppendLine(Path.GetFileName(ModulesPath) + (changed ? ": reimported" : ": unchanged"));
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
