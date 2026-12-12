using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Items.Editor
{
    /// <summary>
    /// Tools/Labyrinth/Items/Build Item Assets: import settings of the textures and sounds of the
    /// stones, flares and chalk, their materials and the <see cref="ItemResources"/> asset. Safe to
    /// run again. The models come from Tools/blender/props/throwables.py; sources in ASSETS.md.
    /// </summary>
    public static class ItemAssetBuilder
    {
        public const string MenuItemPath = "Tools/Labyrinth/Items/Build Item Assets";

        private const string Supplies = "Assets/_Project/Resources/Supplies/";
        private const string ItemsResources = "Assets/_Project/Resources/Items";
        private const string ResourcesAsset = ItemsResources + "/ItemResources.asset";
        private const string MaterialFolder = "Assets/_Project/Materials/Items";
        private const string TextureFolder = "Assets/_Project/Textures/Items/";
        private const string AudioFolder = "Assets/_Project/Audio/Items/";
        private const string StoneSource = "Assets/_Project/Materials/Props/M_Prop_stone_01.mat";
        private const string SmokeFlipbook = "Assets/_Project/Textures/Weather/T_SmokeWisp_8x8.png";
        private const string ChalkAtlas = TextureFolder + "T_ChalkMarks.png";

        [MenuItem(MenuItemPath, priority = 300)]
        public static void BuildFromMenu()
        {
            Debug.Log("[Items] " + Build());
        }

        /// <summary>Applies the settings, makes or refreshes the materials and the resources asset, and reports.</summary>
        public static string Build()
        {
            var report = new StringBuilder();
            EnsureFolder("Assets/_Project/Materials", "Items");
            EnsureFolder("Assets/_Project/Resources", "Items");

            foreach (string set in new[] { "Plastic014B", "Plaster002" })
            {
                Texture(TextureFolder + set + "_1K_Color.jpg", TextureImporterType.Default, true, report);
                Texture(TextureFolder + set + "_1K_NormalGL.jpg", TextureImporterType.NormalMap, false, report);
                Texture(TextureFolder + set + "_1K_MetallicSmoothness.png", TextureImporterType.Default, false, report);
            }

            // The stone wears the scan's own material, as the stones of the world do.
            if (AssetDatabase.LoadAssetAtPath<Material>(Supplies + "StoneSurface.mat") == null)
            {
                report.AppendLine(AssetDatabase.CopyAsset(StoneSource, Supplies + "StoneSurface.mat")
                    ? "copied StoneSurface from M_Prop_stone_01" : "MISSING " + StoneSource);
            }

            Lit(Supplies + "FlareSurface.mat", "Plastic014B", 0.75f, report);
            Lit(Supplies + "ChalkSurface.mat", "Plaster002", 0.3f, report);

            Material flame = Effect(MaterialFolder + "/M_FlareFlame.mat", "Labyrinth/Fire", report);
            if (flame != null)
            {
                flame.SetFloat("_Mode", 0f);
                flame.SetColor("_OuterColor", new Color(2.6f, 0.26f, 0.12f, 1f));
                flame.SetColor("_InnerColor", new Color(5.5f, 2.4f, 1.8f, 1f));
                flame.SetFloat("_Intensity", 1.2f);
                flame.SetFloat("_Speed", 2.4f);
                flame.SetFloat("_Erosion", 0.45f);
            }

            Material sparks = Effect(MaterialFolder + "/M_FlareSparks.mat", "Labyrinth/Fire", report);
            if (sparks != null)
            {
                sparks.SetFloat("_Mode", 1f);
                sparks.SetColor("_InnerColor", new Color(4.5f, 2.2f, 1.3f, 1f));
                sparks.SetFloat("_Intensity", 1f);
            }

            Material smoke = Effect(MaterialFolder + "/M_FlareSmoke.mat", "Labyrinth/Smoke", report);
            if (smoke != null)
            {
                smoke.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(SmokeFlipbook));
                smoke.SetVector("_Flipbook", new Vector4(8f, 8f, 1f, 0f));
                // Flare smoke is thick and pale, a little pink from the strontium.
                smoke.SetColor("_SmokeColor", new Color(0.82f, 0.77f, 0.77f, 0.35f));
                smoke.SetFloat("_Softness", 0.5f);
                smoke.SetFloat("_NearFade", 0.6f);
            }

            // The chalk material only once the mark atlas is there: without it every mark would be
            // a white square.
            Material chalk = null;
            if (AssetImporter.GetAtPath(ChalkAtlas) is TextureImporter atlas)
            {
                if (atlas.alphaSource != TextureImporterAlphaSource.FromInput || !atlas.alphaIsTransparency || atlas.maxTextureSize != 2048)
                {
                    atlas.textureType = TextureImporterType.Default;
                    atlas.alphaSource = TextureImporterAlphaSource.FromInput;
                    atlas.alphaIsTransparency = true;
                    atlas.sRGBTexture = true;
                    atlas.wrapMode = TextureWrapMode.Clamp;
                    atlas.maxTextureSize = 2048;
                    atlas.mipmapEnabled = true;
                    atlas.textureCompression = TextureImporterCompression.CompressedHQ;
                    atlas.SaveAndReimport();
                    report.AppendLine("imported " + ChalkAtlas);
                }

                chalk = Effect(MaterialFolder + "/M_Chalk.mat", "Labyrinth/Chalk", report);
                if (chalk != null)
                {
                    chalk.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(ChalkAtlas));
                }
            }

            ItemResources resources = AssetDatabase.LoadAssetAtPath<ItemResources>(ResourcesAsset);
            if (resources == null)
            {
                resources = ScriptableObject.CreateInstance<ItemResources>();
                AssetDatabase.CreateAsset(resources, ResourcesAsset);
                report.AppendLine("created " + ResourcesAsset);
            }

            resources.StoneImpacts = Clips("stone_impact_", 6, false, report);
            resources.FlareIgnite = Clip(AudioFolder + "flare_ignite_01.ogg", false, report);
            resources.FlareBurn = Clip(AudioFolder + "flare_burn_loop_01.ogg", true, report);
            resources.ChalkStrokes = Clips("chalk_stroke_", 2, false, report);
            resources.FlareFlame = flame;
            resources.FlareSparks = sparks;
            resources.FlareSmoke = smoke;
            resources.Chalk = chalk;
            EditorUtility.SetDirty(resources);
            AssetDatabase.SaveAssets();

            report.Append("stones ").Append(resources.StoneImpacts.Length)
                .Append(", chalk ").Append(resources.ChalkStrokes.Length)
                .Append(", flare ").Append(resources.FlareBurn != null && resources.FlareIgnite != null ? "ok" : "MISSING")
                .Append(", chalk material ").Append(resources.Chalk != null ? "ok" : "not yet");
            return report.ToString();
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static void Texture(string path, TextureImporterType type, bool colour, StringBuilder report)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                report.AppendLine("MISSING " + path);
                return;
            }

            if (importer.textureType == type && importer.sRGBTexture == colour && importer.maxTextureSize == 1024)
            {
                return;
            }

            importer.textureType = type;
            importer.sRGBTexture = colour;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            report.AppendLine("imported " + path);
        }

        private static void Lit(string path, string set, float smoothness, StringBuilder report)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
                report.AppendLine("created " + path);
            }

            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + set + "_1K_Color.jpg"));
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + set + "_1K_NormalGL.jpg"));
            material.SetFloat("_BumpScale", 1f);
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + set + "_1K_MetallicSmoothness.png"));
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
        }

        private static Material Effect(string path, string shaderName, StringBuilder report)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                report.AppendLine("MISSING shader " + shaderName);
                return null;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
                report.AppendLine("created " + path);
            }

            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static AudioClip[] Clips(string prefix, int count, bool streaming, StringBuilder report)
        {
            var clips = new List<AudioClip>(count);
            for (int i = 1; i <= count; i++)
            {
                AudioClip clip = Clip(AudioFolder + prefix + i.ToString("00") + ".ogg", streaming, report);
                if (clip != null)
                {
                    clips.Add(clip);
                }
            }

            return clips.ToArray();
        }

        // Short knocks and strokes wait decoded in memory, so they play the instant they are due;
        // the burning loop stays compressed.
        private static AudioClip Clip(string path, bool loop, StringBuilder report)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                report.AppendLine("MISSING " + path);
                return null;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            AudioClipLoadType load = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            if (settings.loadType != load || settings.compressionFormat != AudioCompressionFormat.Vorbis)
            {
                settings.loadType = load;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
                report.AppendLine("imported " + path);
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
    }
}
