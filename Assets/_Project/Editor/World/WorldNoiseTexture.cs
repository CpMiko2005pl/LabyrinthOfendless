using System;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// The 4-channel noise texture of the world shaders: four tiling fractal noises whose
    /// largest features measure 1/3, 1/8, 1/24 and 1/6 of the tile (r, g, b, a). Every channel
    /// is spread evenly over 0..1, so a shader threshold of t always selects the share t of
    /// the surface.
    /// </summary>
    internal static class WorldNoiseTexture
    {
        public const string AssetName = "T_World_Noise";
        public const int Size = 512;

        private const int Octaves = 4;
        private const int Seed = 0x4C41424E;

        private static readonly int[] s_periods = { 3, 8, 24, 6 };

        /// <summary>The texture as PNG bytes. The same on every run.</summary>
        public static byte[] EncodePng()
        {
            var pixels = new Color32[Size * Size];
            for (int channel = 0; channel < 4; channel++)
            {
                float[] values = Fractal(s_periods[channel], Seed + channel * 7919);
                byte[] levels = Equalize(values);
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 pixel = pixels[i];
                    switch (channel)
                    {
                        case 0: pixel.r = levels[i]; break;
                        case 1: pixel.g = levels[i]; break;
                        case 2: pixel.b = levels[i]; break;
                        default: pixel.a = levels[i]; break;
                    }

                    pixels[i] = pixel;
                }
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
            try
            {
                texture.SetPixels32(pixels);
                return texture.EncodeToPNG();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static float[] Fractal(int period, int seed)
        {
            var values = new float[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = (x + 0.5f) / Size;
                    float v = (y + 0.5f) / Size;
                    float sum = 0f;
                    float amplitude = 1f;
                    int cells = period;
                    for (int octave = 0; octave < Octaves; octave++)
                    {
                        sum += amplitude * Gradient(u * cells, v * cells, cells, seed + octave * 131);
                        amplitude *= 0.5f;
                        cells *= 2;
                    }

                    values[y * Size + x] = sum;
                }
            }

            return values;
        }

        // Replaces every value by its rank, which makes the histogram flat.
        private static byte[] Equalize(float[] values)
        {
            int count = values.Length;
            var order = new int[count];
            for (int i = 0; i < count; i++)
            {
                order[i] = i;
            }

            var keys = (float[])values.Clone();
            Array.Sort(keys, order);

            var levels = new byte[count];
            for (int rank = 0; rank < count; rank++)
            {
                levels[order[rank]] = (byte)Mathf.Min(255, (int)((long)rank * 256 / count));
            }

            return levels;
        }

        // Gradient noise that repeats after `period` cells along both axes.
        private static float Gradient(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            int xa = Wrap(x0, period);
            int ya = Wrap(y0, period);
            int xb = Wrap(x0 + 1, period);
            int yb = Wrap(y0 + 1, period);

            float n00 = Corner(xa, ya, fx, fy, seed);
            float n10 = Corner(xb, ya, fx - 1f, fy, seed);
            float n01 = Corner(xa, yb, fx, fy - 1f, seed);
            float n11 = Corner(xb, yb, fx - 1f, fy - 1f, seed);

            float sx = Fade(fx);
            float sy = Fade(fy);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, sx), Mathf.Lerp(n01, n11, sx), sy);
        }

        private static float Corner(int cellX, int cellY, float dx, float dy, int seed)
        {
            uint h = Hash((uint)cellX, (uint)cellY, (uint)seed);
            float angle = (h & 0xFFFF) * (Mathf.PI * 2f / 65536f);
            return Mathf.Cos(angle) * dx + Mathf.Sin(angle) * dy;
        }

        private static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static int Wrap(int value, int period)
        {
            int rest = value % period;
            return rest < 0 ? rest + period : rest;
        }

        private static uint Hash(uint x, uint y, uint seed)
        {
            unchecked
            {
                uint h = seed ^ (x * 0x85EBCA6Bu) ^ (y * 0xC2B2AE35u);
                h ^= h >> 16;
                h *= 0x7FEB352Du;
                h ^= h >> 15;
                h *= 0x846CA68Bu;
                h ^= h >> 16;
                return h;
            }
        }
    }
}
