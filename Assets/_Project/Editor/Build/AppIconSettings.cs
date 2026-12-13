using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace LabyrinthOfEndless.Build.Editor
{
    public static class AppIconSettings
    {
        private const string Folder = "Assets/_Project/Textures/UI/";
        private const string SplashPath = Folder + "splash_logo_1024.png";

        [MenuItem("Tools/Labyrinth/Build/Apply App Icon")]
        public static void Apply()
        {
            var target = NamedBuildTarget.Standalone;
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "app_icon_1024.png");
            var importer = AssetImporter.GetAtPath(SplashPath) as TextureImporter;
            int count = PlayerSettings.GetIconSizes(target, IconKind.Application).Length;
            if (!icon || !importer || count == 0)
                throw new InvalidOperationException("Missing branding textures or Standalone icon slots.");

            if (importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SplashPath);
            if (!sprite)
                throw new InvalidOperationException("Cannot load splash sprite at " + SplashPath);

            var icons = Enumerable.Repeat(icon, count).ToArray();
            if (!PlayerSettings.GetIcons(target, IconKind.Application).SequenceEqual(icons))
                PlayerSettings.SetIcons(target, icons, IconKind.Application);

            var logos = PlayerSettings.SplashScreen.logos.ToList();
            if (!logos.Any(entry => entry.logo == sprite))
            {
                logos.Add(PlayerSettings.SplashScreenLogo.Create(2f, sprite));
                PlayerSettings.SplashScreen.logos = logos.ToArray();
            }
            AssetDatabase.SaveAssets();
        }
    }
}
