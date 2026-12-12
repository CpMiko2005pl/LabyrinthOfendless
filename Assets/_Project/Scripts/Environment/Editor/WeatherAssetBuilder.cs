using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Environment.Editor
{
    /// <summary>
    /// Tools/Labyrinth/Environment/Build Weather Assets: sets the import settings of the rain
    /// and smoke textures and of the rain and thunder recordings, and fills the
    /// <see cref="WeatherResources"/> asset with them. Safe to run again; it reports what it
    /// found and what is missing. The files themselves and where they come from are listed in
    /// ASSETS.md.
    /// </summary>
    public static class WeatherAssetBuilder
    {
        public const string MenuItemPath = "Tools/Labyrinth/Environment/Build Weather Assets";
        public const string AssetPath = EnvironmentSetup.ResourcesParent + "/" + EnvironmentSetup.ResourcesFolderName + "/" + WeatherResources.ResourceName + ".asset";

        public const string TextureFolder = "Assets/_Project/Textures/Weather/";
        public const string AudioFolder = "Assets/_Project/Audio/Weather/";
        public const string RainStreaksPath = TextureFolder + "T_RainStreaks.png";
        public const string SmokeFlipbookPath = TextureFolder + "T_SmokeWisp_8x8.png";
        public const string SmokePuffsPath = TextureFolder + "T_SmokePuffs_2x2.png";
        public const string FallingLeavesPath = TextureFolder + "T_FallingLeaves_4x4.png";
        public const string FallingAshPath = "Assets/_Project/Models/Props/Popielisko/textures/falling_ash_2x2.png";
        public const string RainLightPath = AudioFolder + "rain_light_loop_01.ogg";
        public const string RainHeavyPath = AudioFolder + "rain_heavy_loop_01.ogg";

        private static readonly string[] s_thunderClose =
        {
            AudioFolder + "thunder_close_01.ogg",
            AudioFolder + "thunder_close_02.ogg",
            AudioFolder + "thunder_close_03.ogg",
        };

        private static readonly string[] s_thunderFar =
        {
            AudioFolder + "thunder_far_01.ogg",
            AudioFolder + "thunder_far_02.ogg",
            AudioFolder + "thunder_far_03.ogg",
        };

        [MenuItem(MenuItemPath, priority = 201)]
        public static void BuildFromMenu()
        {
            Debug.Log("[Weather] " + Build());
        }

        /// <summary>Applies the import settings, fills the resources asset and returns a summary.</summary>
        public static string Build()
        {
            var report = new StringBuilder();

            Texture2D streaks = ImportTexture(RainStreaksPath, 512, report);
            Texture2D flipbook = ImportTexture(SmokeFlipbookPath, 1024, report);
            Texture2D puffs = ImportTexture(SmokePuffsPath, 1024, report);
            Texture2D leaves = ImportTexture(FallingLeavesPath, 512, report);
            Texture2D ash = ImportTexture(FallingAshPath, 256, report);

            AudioClip rainLight = ImportAudio(RainLightPath, true, report);
            AudioClip rainHeavy = ImportAudio(RainHeavyPath, true, report);
            AudioClip[] close = ImportAll(s_thunderClose, report);
            AudioClip[] far = ImportAll(s_thunderFar, report);

            if (!AssetDatabase.IsValidFolder(EnvironmentSetup.ResourcesParent + "/" + EnvironmentSetup.ResourcesFolderName))
            {
                AssetDatabase.CreateFolder(EnvironmentSetup.ResourcesParent, EnvironmentSetup.ResourcesFolderName);
            }

            WeatherResources resources = AssetDatabase.LoadAssetAtPath<WeatherResources>(AssetPath);
            if (resources == null)
            {
                resources = ScriptableObject.CreateInstance<WeatherResources>();
                AssetDatabase.CreateAsset(resources, AssetPath);
                report.AppendLine("created " + AssetPath);
            }

            resources.RainShader = Shader.Find(WeatherResources.RainShaderName);
            resources.SmokeShader = Shader.Find(WeatherResources.SmokeShaderName);
            resources.RainStreaks = streaks;
            resources.SmokeFlipbook = flipbook;
            resources.SmokePuffs = puffs;
            resources.LeafShader = Shader.Find(WeatherResources.LeafShaderName);
            resources.FallingLeaves = leaves;
            resources.FallingAsh = ash;
            resources.RainLight = rainLight;
            resources.RainHeavy = rainHeavy;
            resources.ThunderClose = close;
            resources.ThunderFar = far;
            EditorUtility.SetDirty(resources);
            AssetDatabase.SaveAssets();

            report.Append("resources: rain shader=").Append(Name(resources.RainShader))
                .Append(" smoke shader=").Append(Name(resources.SmokeShader))
                .Append(" leaf shader=").Append(Name(resources.LeafShader))
                .Append(" thunder close=").Append(close.Length).Append(" far=").Append(far.Length);
            return report.ToString();
        }

        private static Texture2D ImportTexture(string path, int maxSize, StringBuilder report)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                report.AppendLine("MISSING texture " + path);
                return null;
            }

            bool changed = importer.textureType != TextureImporterType.Default
                || !importer.alphaIsTransparency
                || importer.wrapMode != TextureWrapMode.Clamp
                || importer.maxTextureSize != maxSize
                || importer.textureCompression != TextureImporterCompression.CompressedHQ
                || !importer.mipmapEnabled;
            if (changed)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 2;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = maxSize;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
                report.AppendLine("imported " + path);
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static AudioClip[] ImportAll(string[] paths, StringBuilder report)
        {
            var clips = new List<AudioClip>(paths.Length);
            foreach (string path in paths)
            {
                AudioClip clip = ImportAudio(path, false, report);
                if (clip != null)
                {
                    clips.Add(clip);
                }
            }

            return clips.ToArray();
        }

        // Rain loops are long and stream from disk; thunder claps are short and wait in memory,
        // so a strike is heard the instant it is due.
        private static AudioClip ImportAudio(string path, bool loop, StringBuilder report)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                report.AppendLine("MISSING sound " + path);
                return null;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            AudioClipLoadType loadType = loop ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
            if (settings.loadType != loadType || settings.compressionFormat != AudioCompressionFormat.Vorbis || importer.forceToMono || !importer.loadInBackground)
            {
                settings.loadType = loadType;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = false;
                importer.loadInBackground = true;
                importer.SaveAndReimport();
                report.AppendLine("imported " + path);
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static string Name(Object asset)
        {
            return asset != null ? asset.name : "MISSING";
        }
    }
}
