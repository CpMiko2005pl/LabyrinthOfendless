using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Sanity.Editor
{
    /// <summary>
    /// Builds <c>Resources/Sanity/SanityLook.asset</c> from the breathing recordings in
    /// <c>Audio/Human</c>, and in Play Mode holds the sanity at a chosen value to see and hear
    /// the hallucinations.
    /// </summary>
    public static class SanityMenu
    {
        private const string AudioFolder = "Assets/_Project/Audio/Human";
        private const string ResourceFolder = "Assets/_Project/Resources/Sanity";
        private const string AssetPath = ResourceFolder + "/SanityLook.asset";

        private static readonly string[] WhisperFiles =
        {
            "breathing_heavy_01.mp3",
            "breathing_heavy_02.mp3",
        };

        [MenuItem("Tools/Labyrinth/Sanity/Build Sanity Assets")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(ResourceFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Resources", "Sanity");
            }

            var whispers = new System.Collections.Generic.List<AudioClip>();
            foreach (string file in WhisperFiles)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioFolder + "/" + file);
                if (clip == null)
                {
                    Debug.LogError($"[Sanity] Missing sound {AudioFolder}/{file}");
                    continue;
                }

                whispers.Add(clip);
            }

            var look = AssetDatabase.LoadAssetAtPath<SanityLook>(AssetPath);
            if (look == null)
            {
                look = ScriptableObject.CreateInstance<SanityLook>();
                AssetDatabase.CreateAsset(look, AssetPath);
            }

            look.Assign(whispers.ToArray());
            EditorUtility.SetDirty(look);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Sanity] Built {AssetPath}: {whispers.Count} whisper clips.");
        }

        [MenuItem("Tools/Labyrinth/Sanity/Hold At 0.55 (steps)")]
        private static void HoldSteps() => Hold(0.55f);

        [MenuItem("Tools/Labyrinth/Sanity/Hold At 0.35 (whispers, sway)")]
        private static void HoldWhispers() => Hold(0.35f);

        [MenuItem("Tools/Labyrinth/Sanity/Hold At 0.1 (everything)")]
        private static void HoldEverything() => Hold(0.1f);

        [MenuItem("Tools/Labyrinth/Sanity/Release")]
        private static void Release() => Hold(null);

        [MenuItem("Tools/Labyrinth/Sanity/Log State")]
        private static void LogState()
        {
            SanityDirector director = SanityDirector.Instance;
            Debug.Log(director != null ? "[Sanity] " + director.Describe() : "[Sanity] No director (enter Play in the Labyrinth scene).");
        }

        [MenuItem("Tools/Labyrinth/Sanity/Hold At 0.55 (steps)", true)]
        [MenuItem("Tools/Labyrinth/Sanity/Hold At 0.35 (whispers, sway)", true)]
        [MenuItem("Tools/Labyrinth/Sanity/Hold At 0.1 (everything)", true)]
        [MenuItem("Tools/Labyrinth/Sanity/Release", true)]
        [MenuItem("Tools/Labyrinth/Sanity/Log State", true)]
        private static bool InPlay() => Application.isPlaying;

        private static void Hold(float? value)
        {
            SanityDirector director = SanityDirector.Instance;
            if (director == null)
            {
                Debug.LogWarning("[Sanity] No director (enter Play in the Labyrinth scene).");
                return;
            }

            director.Force(value);
            Debug.Log("[Sanity] " + director.Describe());
        }
    }
}
