using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Footprints.Editor
{
    /// <summary>
    /// Builds <c>Resources/Footprints/M_Footprints.mat</c> from the print atlas rendered
    /// by <c>Tools/blender/footprints/make_prints.py</c>, and holds the debug ash menu.
    /// The material copies its setup from the blood drops' (the same lit transparent
    /// decal recipe), so a print shades like a drop of blood does. The menu sets
    /// <see cref="AshGround.DebugOverride"/>: the choice rides into Play through the
    /// editor session and is never part of the game or the save — set it back to
    /// "As World" when done, or tests of other lands will grow footprints.
    /// </summary>
    [InitializeOnLoad]
    public static class FootprintAssetBuilder
    {
        private const string ResourceFolder = "Assets/_Project/Resources/Footprints";
        private const string TexturePath = ResourceFolder + "/T_Footprints.png";
        private const string MaterialPath = ResourceFolder + "/M_Footprints.mat";
        private const string BloodMaterialPath = "Assets/_Project/Resources/Blood/M_BloodDrops.mat";
        private const string OverrideKey = "Labyrinth.Footprints.DebugAsh";

        static FootprintAssetBuilder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Labyrinth/Footprints/Build Footprint Assets")]
        public static void Build()
        {
            EnsureFolder("Assets/_Project/Resources", "Footprints");
            ConfigureTexture();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (texture == null)
            {
                Debug.LogError($"[Footprints] Missing atlas {TexturePath}; render it with Tools/blender/footprints/make_prints.py.");
                return;
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            var blood = AssetDatabase.LoadAssetAtPath<Material>(BloodMaterialPath);
            if (material == null)
            {
                material = blood != null ? new Material(blood) : new Material(Shader.Find("Universal Render Pipeline/Particles/Simple Lit"));
                material.name = "M_Footprints";
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else if (blood != null)
            {
                material.CopyPropertiesFromMaterial(blood);
            }

            material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", Color.white);
            }

            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Footprints] Built {MaterialPath} on the blood-drops recipe, atlas {texture.width}x{texture.height}.");
        }

        [MenuItem("Tools/Labyrinth/Footprints/Debug Ash/As World")]
        private static void SetAsWorld() => SetOverride(AshDebugOverride.AsWorld);

        [MenuItem("Tools/Labyrinth/Footprints/Debug Ash/Everywhere")]
        private static void SetEverywhere() => SetOverride(AshDebugOverride.Everywhere);

        [MenuItem("Tools/Labyrinth/Footprints/Debug Ash/Nowhere")]
        private static void SetNowhere() => SetOverride(AshDebugOverride.Nowhere);

        [MenuItem("Tools/Labyrinth/Footprints/Debug Ash/As World", true)]
        private static bool CheckAsWorld() => Check(AshDebugOverride.AsWorld);

        [MenuItem("Tools/Labyrinth/Footprints/Debug Ash/Everywhere", true)]
        private static bool CheckEverywhere() => Check(AshDebugOverride.Everywhere);

        [MenuItem("Tools/Labyrinth/Footprints/Debug Ash/Nowhere", true)]
        private static bool CheckNowhere() => Check(AshDebugOverride.Nowhere);

        [MenuItem("Tools/Labyrinth/Footprints/Wipe Prints (gust)")]
        private static void Wipe()
        {
            FootprintSystem.WipeAll();
            Debug.Log("[Footprints] A gust buried every print.");
        }

        [MenuItem("Tools/Labyrinth/Footprints/Log State")]
        private static void LogState()
        {
            FootprintSystem system = FootprintSystem.Active;
            if (system == null)
            {
                Debug.Log($"[Footprints] No system (not in a labyrinth). Override: {AshGround.DebugOverride}.");
                return;
            }

            Debug.Log($"[Footprints] {system.PrintCount} prints, override {AshGround.DebugOverride}, " +
                $"update avg {system.AverageUpdateMs:F3} ms, max {system.MaxUpdateMs:F3} ms.");
        }

        private static bool Check(AshDebugOverride value)
        {
            Menu.SetChecked("Tools/Labyrinth/Footprints/Debug Ash/" + NameOf(value), Current() == value);
            return true;
        }

        private static string NameOf(AshDebugOverride value)
        {
            switch (value)
            {
                case AshDebugOverride.Everywhere: return "Everywhere";
                case AshDebugOverride.Nowhere: return "Nowhere";
                default: return "As World";
            }
        }

        private static AshDebugOverride Current()
        {
            return (AshDebugOverride)SessionState.GetInt(OverrideKey, (int)AshGround.DebugOverride);
        }

        private static void SetOverride(AshDebugOverride value)
        {
            SessionState.SetInt(OverrideKey, (int)value);
            AshGround.DebugOverride = value;
            Debug.Log($"[Footprints] Debug ash: {value}.");
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode)
            {
                AshGround.DebugOverride = Current();
            }
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static void ConfigureTexture()
        {
            if (!(AssetImporter.GetAtPath(TexturePath) is TextureImporter importer))
            {
                Debug.LogError($"[Footprints] Missing texture {TexturePath}");
                return;
            }

            bool changed = !importer.sRGBTexture || importer.alphaSource != TextureImporterAlphaSource.FromInput
                || !importer.alphaIsTransparency || importer.maxTextureSize != 1024 || !importer.mipmapEnabled
                || importer.textureCompression != TextureImporterCompression.CompressedHQ;
            if (!changed)
            {
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
    }
}
