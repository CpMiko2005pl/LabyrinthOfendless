using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Build.Editor
{
    /// <summary>
    /// Restores player settings that reverted to fresh-project defaults when the
    /// settings file was regenerated (13 December, muse22): Linear color space,
    /// GPU skinning, GPUBatched mesh deformation, the new Input System handler,
    /// bundle version 0.1.0 and the splash background color from HEAD.
    /// Company name, scenes, app icon and splash logo are NOT set here; they
    /// belong to FirstBuildSettings and AppIconSettings.
    /// Idempotent: running it twice changes nothing the second time.
    /// </summary>
    public static class PlayerSettingsRestore
    {
        public const string MenuPath = "Tools/Labyrinth/Build/Restore Player Settings";

        public const string BundleVersion = "0.1.0";
        public static readonly Color SplashBackground = new Color(0.13725491f, 0.12156863f, 0.1254902f, 1f);

        [MenuItem(MenuPath)]
        public static void ApplyFromMenu()
        {
            Debug.Log("[Build] " + Apply());
        }

        /// <summary>Restores the reverted settings; returns a one-line report of what changed.</summary>
        public static string Apply()
        {
            var changes = new List<string>();

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
                changes.Add("colorSpace: Linear");
            }

            if (!PlayerSettings.gpuSkinning)
            {
                PlayerSettings.gpuSkinning = true;
                changes.Add("gpuSkinning: true");
            }

            if (PlayerSettings.meshDeformation != MeshDeformation.GPUBatched)
            {
                PlayerSettings.meshDeformation = MeshDeformation.GPUBatched;
                changes.Add("meshDeformation: GPUBatched");
            }

            if (PlayerSettings.bundleVersion != BundleVersion)
            {
                PlayerSettings.bundleVersion = BundleVersion;
                changes.Add("bundleVersion: " + BundleVersion);
            }

            if (PlayerSettings.SplashScreen.backgroundColor != SplashBackground)
            {
                PlayerSettings.SplashScreen.backgroundColor = SplashBackground;
                changes.Add("splashBackground: HEAD color");
            }

            // The active input handler has no public PlayerSettings API; the settings
            // UI edits it through a SerializedObject on the loaded settings asset.
            Object settings = AssetDatabase.LoadMainAssetAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings != null)
            {
                var serialized = new SerializedObject(settings);
                SerializedProperty handler = serialized.FindProperty("activeInputHandler");
                if (handler != null && handler.intValue != 1)
                {
                    handler.intValue = 1;
                    serialized.ApplyModifiedProperties();
                    changes.Add("activeInputHandler: InputSystem (1)");
                }
            }

            AssetDatabase.SaveAssets();
            return changes.Count == 0 ? "player settings already restored" : string.Join("; ", changes);
        }
    }
}
