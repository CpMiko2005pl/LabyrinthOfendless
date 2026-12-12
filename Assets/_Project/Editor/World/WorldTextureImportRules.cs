using System.IO;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// Import settings of the stone and ground textures, set from code so nobody has to click
    /// through sixty inspectors: normal maps as normal maps, data maps linear, 2K at most.
    /// </summary>
    internal static class WorldTextureImportRules
    {
        /// <summary>What a texture file holds, told from its name.</summary>
        public enum MapKind
        {
            Unknown,
            Color,
            Normal,
            Data,
            PackedMask,
            Noise,
        }

        private const int ScanSize = 2048;
        private const int DataSize = 1024;
        private const int AnisoLevel = 8;

        /// <summary>
        /// Tells the map kind from the file name. Poly Haven: diff / col / diffuse, nor_gl, arm,
        /// disp / height. ambientCG: Color, NormalGL, Roughness, AmbientOcclusion, Displacement.
        /// </summary>
        public static MapKind Classify(string assetPath)
        {
            string name = Path.GetFileNameWithoutExtension(assetPath);
            if (name.EndsWith(WorldMaskPacker.MaskSuffix))
            {
                return MapKind.PackedMask;
            }

            if (name == WorldNoiseTexture.AssetName)
            {
                return MapKind.Noise;
            }

            if (name.Contains("_nor_gl") || name.Contains("_NormalGL"))
            {
                return MapKind.Normal;
            }

            if (name.Contains("_diff_") || name.Contains("_col_") || name.Contains("_diffuse_") || name.EndsWith("_Color"))
            {
                return MapKind.Color;
            }

            if (name.Contains("_arm_") || name.Contains("_disp_") || name.Contains("_height_")
                || name.EndsWith("_Roughness") || name.EndsWith("_AmbientOcclusion") || name.EndsWith("_Displacement"))
            {
                return MapKind.Data;
            }

            return MapKind.Unknown;
        }

        /// <summary>
        /// Applies the rules to every texture under the given folders. Returns how many
        /// textures had to be reimported; a second run changes nothing.
        /// </summary>
        public static int Apply(params string[] folders)
        {
            int changed = 0;
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", folders);
            foreach (string guid in guids)
            {
                if (ApplyTo(AssetDatabase.GUIDToAssetPath(guid)))
                {
                    changed++;
                }
            }

            return changed;
        }

        /// <summary>Applies the rules to one texture. Returns true when it was reimported.</summary>
        public static bool ApplyTo(string assetPath)
        {
            MapKind kind = Classify(assetPath);
            if (kind == MapKind.Unknown || !(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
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
            importer.alphaIsTransparency = false;
            importer.crunchedCompression = false;

            switch (kind)
            {
                case MapKind.Color:
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = true;
                    importer.alphaSource = TextureImporterAlphaSource.None;
                    importer.maxTextureSize = ScanSize;
                    importer.anisoLevel = AnisoLevel;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    break;

                case MapKind.Normal:
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.maxTextureSize = ScanSize;
                    importer.anisoLevel = AnisoLevel;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    break;

                case MapKind.Data:
                    // Only read by the mask packer; the materials use the packed masks instead.
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = false;
                    importer.alphaSource = TextureImporterAlphaSource.None;
                    importer.maxTextureSize = DataSize;
                    importer.anisoLevel = 1;
                    importer.textureCompression = TextureImporterCompression.Compressed;
                    break;

                case MapKind.PackedMask:
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = false;
                    importer.alphaSource = TextureImporterAlphaSource.None;
                    importer.maxTextureSize = DataSize;
                    importer.anisoLevel = AnisoLevel;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    break;

                case MapKind.Noise:
                    // Thresholds are cut out of this texture, so block compression would show.
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = false;
                    importer.alphaSource = TextureImporterAlphaSource.FromInput;
                    importer.maxTextureSize = WorldNoiseTexture.Size;
                    importer.anisoLevel = 1;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    break;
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
