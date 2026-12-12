using System.IO;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// Import settings of the water textures (Textures/Water), set from code: the ripple normal
    /// maps as normal maps, the rain ring atlas as linear data in high-quality compression (it
    /// holds normals), duckweed and leaves as colour with their cover in alpha.
    /// </summary>
    internal static class WaterTextureImportRules
    {
        public const string Folder = WorldMaterialBuilder.ScanRoot + "/Water";
        public const string RipplesAPath = Folder + "/T_Water_RipplesA_Normal.png";
        public const string RipplesBPath = Folder + "/T_Water_RipplesB_Normal.png";
        public const string RainRingsPath = Folder + "/T_Water_RainRings.png";
        public const string DuckweedPath = Folder + "/T_Water_Duckweed.png";
        public const string LeavesPath = Folder + "/T_Water_Leaves.png";

        /// <summary>Applies the rules to every texture of the folder; returns how many were reimported.</summary>
        public static int Apply()
        {
            int changed = 0;
            foreach (string path in new[] { RipplesAPath, RipplesBPath, RainRingsPath, DuckweedPath, LeavesPath })
            {
                if (File.Exists(path) && ApplyTo(path))
                {
                    changed++;
                }
            }

            return changed;
        }

        private static bool ApplyTo(string assetPath)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
            {
                return false;
            }

            string before = EditorJsonUtility.ToJson(importer);
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.crunchedCompression = false;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.maxTextureSize = 2048;
            importer.anisoLevel = 4;

            string name = Path.GetFileNameWithoutExtension(assetPath);
            if (name.EndsWith("_Normal"))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.alphaIsTransparency = false;
            }
            else if (assetPath == RainRingsPath)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.alphaIsTransparency = false;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 1024;
            }

            if (EditorJsonUtility.ToJson(importer) == before)
            {
                return false;
            }

            importer.SaveAndReimport();
            return true;
        }
    }
}
