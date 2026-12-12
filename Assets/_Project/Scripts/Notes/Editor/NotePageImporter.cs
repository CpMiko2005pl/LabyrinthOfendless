using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Notes.Editor
{
    /// <summary>
    /// Import rules for the page pictures in <c>Resources/Notes/</c>, so a page added later
    /// (<c>leaf-22.jpg</c> …) reads as sharply as the rest without touching its settings:
    /// kept at its own size (not stretched to a power of two, which would change its
    /// proportions), uncompressed so the handwriting stays crisp, with mipmaps for the sheet
    /// lying on the ground.
    /// </summary>
    internal sealed class NotePageImporter : AssetPostprocessor
    {
        private const string Folder = "Assets/_Project/Resources/Notes/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder) || !(assetImporter is TextureImporter importer)) return;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 2048;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false;
        }

        [MenuItem("Tools/Labyrinth/Notes/Reimport Page Pictures")]
        private static void ReimportPages()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder.TrimEnd('/') }))
            {
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            }
        }
    }
}
