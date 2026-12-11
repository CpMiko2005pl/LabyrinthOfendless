using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LabyrinthOfEndless.Editor
{
    /// <summary>
    /// Creates and opens the empty scene in which the whole game builds itself from code.
    /// </summary>
    public static class LabyrinthSceneTools
    {
        public const string SceneFolder = "Assets/_Project/Scenes";
        public const string ScenePath = SceneFolder + "/" + GameScenes.Labyrinth + ".unity";

        [MenuItem("Tools/Labyrinth/Open Labyrinth Scene", priority = 0)]
        public static void OpenLabyrinthScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Labyrinth] Stop Play Mode before opening the Labyrinth scene.");
                return;
            }

            EnsureLabyrinthScene();
            if (SceneManager.GetActiveScene().path == ScenePath)
            {
                return;
            }

            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
        }

        /// <summary>
        /// Makes sure the Labyrinth scene exists (empty) and is the first scene in Build
        /// Settings. Returns true when something had to be created or changed.
        /// </summary>
        public static bool EnsureLabyrinthScene()
        {
            bool changed = false;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                CreateEmptyScene();
                changed = true;
            }

            if (PutFirstInBuildSettings())
            {
                changed = true;
            }

            if (changed)
            {
                AssetDatabase.SaveAssets();
            }

            return changed;
        }

        private static void CreateEmptyScene()
        {
            EnsureFolder(SceneFolder);

            // Create it next to the open scene, so whatever is being edited stays open.
            bool activeSceneIsSaved = !string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
            NewSceneMode mode = activeSceneIsSaved ? NewSceneMode.Additive : NewSceneMode.Single;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (mode == NewSceneMode.Additive)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool PutFirstInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Count > 0 && scenes[0].path == ScenePath && scenes[0].enabled)
            {
                return false;
            }

            scenes.RemoveAll(scene => scene.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            return true;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            int slash = folder.LastIndexOf('/');
            string parent = folder.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
        }
    }
}
