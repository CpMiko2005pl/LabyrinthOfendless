using System.IO;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// Reads the separate data maps of a scanned material straight from the source files and
    /// packs them into the one mask the world shaders sample: r = ambient occlusion,
    /// g = roughness, b = height. Also measures what the shaders need to know about a scan
    /// (average brightness, tilt of the normal map).
    /// </summary>
    internal static class WorldMaskPacker
    {
        public const string MaskSuffix = "_Mask";
        public const int MaskSize = 1024;

        private const float OcclusionWhitePercentile = 0.97f;
        private const float HeightLowPercentile = 0.01f;
        private const float HeightHighPercentile = 0.99f;

        /// <summary>
        /// Packs one mask as PNG bytes. Occlusion and roughness may come from one file (Poly
        /// Haven "arm": r and g) or from two (ambientCG), the height from a third.
        /// <para>
        /// Occlusion is rescaled so that open, flat parts of the scan are white: several scans
        /// ship an occlusion map that is dark all over, which would dim the whole wall instead
        /// of its crevices. Height is stretched to the full 0..1, because the shaders blend
        /// layers by comparing heights of different scans.
        /// </para>
        /// </summary>
        public static byte[] Pack(string occlusionFile, int occlusionChannel, string roughnessFile, int roughnessChannel, string heightFile)
        {
            float[] occlusion = LoadChannel(occlusionFile, occlusionChannel);
            float[] roughness = roughnessFile == occlusionFile && roughnessChannel == occlusionChannel
                ? occlusion
                : LoadChannel(roughnessFile, roughnessChannel);
            float[] height = LoadChannel(heightFile, 0);

            float white = Mathf.Max(Percentile(occlusion, OcclusionWhitePercentile), 0.05f);
            float low = Percentile(height, HeightLowPercentile);
            float high = Mathf.Max(Percentile(height, HeightHighPercentile), low + 0.01f);

            var pixels = new Color32[MaskSize * MaskSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = new Color32(
                    ToByte(occlusion[i] / white),
                    ToByte(roughness[i]),
                    ToByte((height[i] - low) / (high - low)),
                    255);
            }

            var texture = new Texture2D(MaskSize, MaskSize, TextureFormat.RGB24, false, true);
            try
            {
                texture.SetPixels32(pixels);
                return texture.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        /// <summary>Average luminance of a colour map, in linear space as the shader sees it.</summary>
        public static float AverageLinearLuminance(string colorFile)
        {
            Color32[] pixels = LoadPixels(colorFile, out int _, out int _);
            double sum = 0d;
            int count = 0;
            for (int i = 0; i < pixels.Length; i += 3)
            {
                Color32 pixel = pixels[i];
                sum += 0.2126f * Mathf.GammaToLinearSpace(pixel.r / 255f)
                    + 0.7152f * Mathf.GammaToLinearSpace(pixel.g / 255f)
                    + 0.0722f * Mathf.GammaToLinearSpace(pixel.b / 255f);
                count++;
            }

            return (float)(sum / count);
        }

        /// <summary>Average colour of a colour map, in linear space as the shader sees it.</summary>
        public static Color AverageLinearColor(string colorFile)
        {
            Color32[] pixels = LoadPixels(colorFile, out int _, out int _);
            double r = 0d;
            double g = 0d;
            double b = 0d;
            int count = 0;
            for (int i = 0; i < pixels.Length; i += 3)
            {
                Color32 pixel = pixels[i];
                r += Mathf.GammaToLinearSpace(pixel.r / 255f);
                g += Mathf.GammaToLinearSpace(pixel.g / 255f);
                b += Mathf.GammaToLinearSpace(pixel.b / 255f);
                count++;
            }

            return new Color((float)(r / count), (float)(g / count), (float)(b / count), 1f);
        }

        /// <summary>
        /// Mean x and y of a tangent-space normal map: the constant tilt the shader subtracts.
        /// <paramref name="meanLength"/> is the average vector length, close to 1 for a healthy
        /// map and well above it for one that was saved with a gamma curve.
        /// </summary>
        public static Vector2 NormalTilt(string normalFile, out float meanLength)
        {
            Color32[] pixels = LoadPixels(normalFile, out int _, out int _);
            double sumX = 0d;
            double sumY = 0d;
            double sumLength = 0d;
            int count = 0;
            for (int i = 0; i < pixels.Length; i += 3)
            {
                Color32 pixel = pixels[i];
                float x = pixel.r / 127.5f - 1f;
                float y = pixel.g / 127.5f - 1f;
                float z = pixel.b / 127.5f - 1f;
                sumX += x;
                sumY += y;
                sumLength += Mathf.Sqrt(x * x + y * y + z * z);
                count++;
            }

            meanLength = (float)(sumLength / count);
            return new Vector2((float)(sumX / count), (float)(sumY / count));
        }

        // One channel of an image file, box-filtered down to MaskSize x MaskSize, 0..1.
        private static float[] LoadChannel(string file, int channel)
        {
            Color32[] pixels = LoadPixels(file, out int width, out int height);
            if (width != height || width % MaskSize != 0)
            {
                throw new IOException($"{file} is {width} x {height}; expected a square whose side is a multiple of {MaskSize}.");
            }

            int factor = width / MaskSize;
            float scale = 1f / (255f * factor * factor);
            var values = new float[MaskSize * MaskSize];
            for (int y = 0; y < MaskSize; y++)
            {
                for (int x = 0; x < MaskSize; x++)
                {
                    int sum = 0;
                    for (int sy = 0; sy < factor; sy++)
                    {
                        int row = (y * factor + sy) * width + x * factor;
                        for (int sx = 0; sx < factor; sx++)
                        {
                            Color32 pixel = pixels[row + sx];
                            sum += channel == 0 ? pixel.r : channel == 1 ? pixel.g : pixel.b;
                        }
                    }

                    values[y * MaskSize + x] = sum * scale;
                }
            }

            return values;
        }

        private static Color32[] LoadPixels(string file, out int width, out int height)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(file), false))
                {
                    throw new IOException($"Cannot decode {file}.");
                }

                width = texture.width;
                height = texture.height;
                return texture.GetPixels32();
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private static float Percentile(float[] values, float share)
        {
            var histogram = new int[256];
            for (int i = 0; i < values.Length; i++)
            {
                histogram[Mathf.Clamp((int)(values[i] * 255f + 0.5f), 0, 255)]++;
            }

            int target = Mathf.RoundToInt(values.Length * share);
            int seen = 0;
            for (int level = 0; level < 256; level++)
            {
                seen += histogram[level];
                if (seen >= target)
                {
                    return level / 255f;
                }
            }

            return 1f;
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        }
    }
}
