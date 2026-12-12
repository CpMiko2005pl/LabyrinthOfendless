using UnityEngine;

namespace LabyrinthOfEndless.UI
{
    /// <summary>
    /// The few shapes the HUD needs, drawn into textures at startup, so the HUD needs no image
    /// assets: a soft dot, a bullet and a vignette. White, so an Image tints them.
    /// </summary>
    internal static class HudSprites
    {
        /// <summary>A round dot with a soft edge.</summary>
        public static Sprite Dot(int size)
        {
            return Draw(size, size, (x, y) =>
            {
                float distance = new Vector2(x - 0.5f, y - 0.5f).magnitude * 2f;
                return Mathf.Clamp01((1f - distance) * size * 0.5f);
            });
        }

        /// <summary>A cartridge seen from the side: a rounded tip on a straight case.</summary>
        public static Sprite Bullet(int width, int height)
        {
            float tipStart = 1f - (float)width / height;
            return Draw(width, height, (x, y) =>
            {
                float edge = Mathf.Min(x, 1f - x) * width;
                if (y > tipStart)
                {
                    float t = (y - tipStart) / (1f - tipStart);
                    float halfWidth = Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)) * 0.5f;
                    edge = (halfWidth - Mathf.Abs(x - 0.5f)) * width;
                }

                float bottom = y * height;
                return Mathf.Clamp01(Mathf.Min(edge, bottom) + 0.5f);
            });
        }

        /// <summary>Clear in the middle, opaque towards the edges and corners. Dithered, so the stretched gradient shows no rings.</summary>
        public static Sprite Vignette(int size)
        {
            return Draw(size, size, (x, y) =>
            {
                float distance = new Vector2(x - 0.5f, y - 0.5f).magnitude * 2f;
                float noise = Mathf.Repeat(Mathf.Sin(x * 12.9898f * size + y * 78.233f * size) * 43758.5453f, 1f);
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.25f, distance)) + (noise - 0.5f) * 3f / 255f;
            });
        }

        public static Sprite CornerShade()
        {
            return Draw(96, 48, (x, y) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(x * x + y * y)));
        }

        private static Sprite Draw(int width, int height, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float a = alpha((x + 0.5f) / width, (y + 0.5f) / height);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
