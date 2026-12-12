using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Build.Editor
{
    /// <summary>
    /// Applies the coordinator's first-build decisions from docs/gotowosc-builda.md:
    /// only Labyrinth.unity stays enabled in the build (SampleScene.unity stays on disk
    /// but disabled) and the company name becomes CpMiko2005pl while product, version
    /// and the Mono scripting backend stay as they are. Idempotent: running it twice
    /// changes nothing the second time.
    /// </summary>
    public static class FirstBuildSettings
    {
        public const string MenuPath = "Tools/Labyrinth/Build/Apply First Build Settings";

        public const string LabyrinthScenePath = "Assets/_Project/Scenes/Labyrinth.unity";
        public const string SampleScenePath = "Assets/Scenes/SampleScene.unity";
        public const string CompanyName = "CpMiko2005pl";

        [MenuItem(MenuPath)]
        public static void ApplyFromMenu()
        {
            Debug.Log("[Build] " + Apply());
        }

        /// <summary>Applies the first-build settings; returns a one-line report of what changed.</summary>
        public static string Apply()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            bool scenesChanged = false;

            EditorBuildSettingsScene labyrinth = scenes.FirstOrDefault(s => s.path == LabyrinthScenePath);
            if (labyrinth == null)
            {
                scenes.Add(new EditorBuildSettingsScene(LabyrinthScenePath, true));
                scenesChanged = true;
            }
            else if (!labyrinth.enabled)
            {
                labyrinth.enabled = true;
                scenesChanged = true;
            }

            foreach (EditorBuildSettingsScene scene in scenes)
            {
                if (scene.path != LabyrinthScenePath && scene.enabled)
                {
                    scene.enabled = false;
                    scenesChanged = true;
                }
            }

            if (scenesChanged)
            {
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            var changes = new List<string>();
            if (scenesChanged)
            {
                changes.Add("scenes: only Labyrinth.unity enabled");
            }

            if (PlayerSettings.companyName != CompanyName)
            {
                PlayerSettings.companyName = CompanyName;
                changes.Add("company: " + CompanyName);
            }

            if (PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone) != ScriptingImplementation.Mono2x)
            {
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                changes.Add("backend: Mono2x");
            }

            AssetDatabase.SaveAssets();
            return changes.Count == 0 ? "first build settings already applied" : string.Join("; ", changes);
        }
    }
}
