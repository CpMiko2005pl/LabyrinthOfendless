using System.Globalization;
using System.IO;
using System.Text;
using LabyrinthOfEndless.Maze.Decoration;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// Builds what the vegetation needs to be drawn: one packed texture per plant (colour with
    /// the opacity in alpha, which the sources ship as a separate file), import settings, the
    /// ivy, grass and fern materials of Labyrinth/Foliage and the
    /// <see cref="FoliageVisualSettings"/> asset the vegetation system loads.
    /// <para>
    /// Safe to run again: it overwrites what it made before. As with the world materials, a
    /// material is rebuilt from the shader's defaults plus the values in <see cref="s_plants"/>,
    /// so the look is tuned there and in the shader, not in the Inspector.
    /// </para>
    /// </summary>
    public static class FoliageMaterialBuilder
    {
        public const string MenuPath = "Tools/Labyrinth/Build Foliage Materials";

        public const string SourceFolder = "Assets/_Project/Textures/Foliage";
        public const string PackedFolder = SourceFolder + "/Packed";
        public const string ShaderName = "Labyrinth/Foliage";
        public const string SettingsPath = WorldMaterialBuilder.SettingsFolder + "/" + FoliageVisualSettings.ResourceName + ".asset";

        /// <summary>Side of the packed textures. A leaf still gets about 300 texels across.</summary>
        public const int PackedSize = 1024;

        // The cutoff the mip chain keeps the leaf area for; the shader default of _Cutoff.
        private const float CoverageCutoff = 0.4f;

        private sealed class Plant
        {
            public string Name;
            public string ColorFile;
            public string OpacityFile;
            public string NormalFile;
            public bool PaintStem;
            public (string property, float value)[] Floats;
            public (string property, Color value)[] Colors;

            public string PackedPath => PackedFolder + "/T_Foliage_" + Name + ".png";

            public string MaterialPath => WorldMaterialBuilder.MaterialFolder + "/M_Foliage_" + Name + ".mat";
        }

        private static readonly Plant[] s_plants =
        {
            new Plant
            {
                Name = "Ivy",
                ColorFile = SourceFolder + "/LeafSet017/LeafSet017_2K-JPG_Color.jpg",
                OpacityFile = SourceFolder + "/LeafSet017/LeafSet017_2K-JPG_Opacity.jpg",
                NormalFile = SourceFolder + "/LeafSet017/LeafSet017_2K-JPG_NormalGL.jpg",
                PaintStem = true,
                Colors = new[] { ("_Tint", new Color(0.27f, 0.36f, 0.21f)) },
                Floats = new[]
                {
                    ("_NormalBend", 0.45f), ("_BaseOcclusion", 0.7f), ("_DryAmount", 0.06f), ("_Translucency", 0.6f),
                    ("_Saturation", 0.65f), ("_Smoothness", 0.15f), ("_WetSmoothness", 0.5f),
                    ("_SwayAmplitude", 0.30f), ("_FlutterAmplitude", 0.012f), ("_WindSurfaceLock", 1f),
                    ("_FadeStart", 70f), ("_FadeEnd", 150f),
                },
            },
            new Plant
            {
                Name = "Grass",
                ColorFile = SourceFolder + "/Foliage001/Foliage001_2K-JPG_Color.jpg",
                OpacityFile = SourceFolder + "/Foliage001/Foliage001_2K-JPG_Opacity.jpg",
                NormalFile = SourceFolder + "/Foliage001/Foliage001_2K-JPG_NormalGL.jpg",
                Colors = new[] { ("_Tint", new Color(0.39f, 0.43f, 0.25f)), ("_DryColor", new Color(0.62f, 0.56f, 0.36f)) },
                Floats = new[]
                {
                    ("_Cutoff", 0.35f), ("_NormalBend", 0.75f), ("_BaseOcclusion", 0.45f), ("_DryAmount", 0.45f),
                    ("_Variation", 0.3f), ("_Translucency", 0.5f), ("_Smoothness", 0.1f), ("_WetSmoothness", 0.4f), ("_Saturation", 0.7f),
                    ("_SwayAmplitude", 0.22f), ("_SwayFrequency", 1.8f), ("_FlutterAmplitude", 0.006f), ("_WindSurfaceLock", 0f),
                    ("_FadeStart", 28f), ("_FadeEnd", 75f),
                },
            },
            new Plant
            {
                Name = "Fern",
                ColorFile = SourceFolder + "/fern_02/fern_02_diff_2k.jpg",
                OpacityFile = SourceFolder + "/fern_02/fern_02_alpha_2k.png",
                NormalFile = SourceFolder + "/fern_02/fern_02_nor_gl_2k.jpg",
                Colors = new[] { ("_Tint", new Color(0.26f, 0.37f, 0.18f)) },
                Floats = new[]
                {
                    ("_NormalBend", 0.6f), ("_BaseOcclusion", 0.5f), ("_DryAmount", 0.05f),
                    ("_Saturation", 0.7f), ("_Smoothness", 0.12f), ("_WetSmoothness", 0.42f),
                    ("_SwayAmplitude", 0.10f), ("_FlutterAmplitude", 0.008f), ("_WindSurfaceLock", 0f),
                    ("_FadeStart", 35f), ("_FadeEnd", 85f),
                },
            },
        };

        [MenuItem(MenuPath, priority = 21)]
        public static void BuildFromMenu()
        {
            Debug.Log(Build());
        }

        /// <summary>Builds or refreshes all foliage assets and returns a short report.</summary>
        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "[Labyrinth] Stop Play Mode before building the foliage materials.";
            }

            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                return $"[Labyrinth] Shader '{ShaderName}' was not found; nothing built.";
            }

            WorldMaterialBuilder.EnsureFolder(PackedFolder);
            WorldMaterialBuilder.EnsureFolder(WorldMaterialBuilder.MaterialFolder);
            WorldMaterialBuilder.EnsureFolder(WorldMaterialBuilder.SettingsFolder);

            var report = new StringBuilder("[Labyrinth] Foliage materials built.\n");
            var materials = new Material[s_plants.Length];

            for (int i = 0; i < s_plants.Length; i++)
            {
                Plant plant = s_plants[i];
                byte[] png = Pack(plant, out Color average, out float coverage);
                bool written = WorldMaterialBuilder.WriteTexture(plant.PackedPath, png);
                bool imported = ApplyPackedImport(plant.PackedPath) | ApplyNormalImport(plant.NormalFile);

                Material material = WorldMaterialBuilder.LoadOrCreateMaterial(plant.MaterialPath, shader);
                WorldMaterialBuilder.ResetToShaderDefaults(material);
                material.SetTexture("_BaseMap", WorldMaterialBuilder.LoadTexture(plant.PackedPath));
                material.SetTexture("_NormalMap", WorldMaterialBuilder.LoadTexture(plant.NormalFile));

                // SetVector: the value is linear already and must not be converted like a colour.
                material.SetVector("_AverageColor", average);
                foreach ((string property, Color value) in plant.Colors)
                {
                    material.SetColor(property, value);
                }

                foreach ((string property, float value) in plant.Floats)
                {
                    material.SetFloat(property, value);
                }

                EditorUtility.SetDirty(material);
                materials[i] = material;

                report.Append(string.Format(
                    CultureInfo.InvariantCulture,
                    "  {0}: {1}{2}{3}, opaque share {4:P0}, average linear colour ({5:F3}, {6:F3}, {7:F3})\n",
                    plant.Name, plant.PackedPath, written ? " (written)" : string.Empty, imported ? " (import settings changed)" : string.Empty,
                    coverage, average.r, average.g, average.b));
            }

            FoliageVisualSettings settings = AssetDatabase.LoadAssetAtPath<FoliageVisualSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<FoliageVisualSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }

            settings.IvyMaterial = materials[0];
            settings.GrassMaterial = materials[1];
            settings.FernMaterial = materials[2];
            EditorUtility.SetDirty(settings);

            AssetDatabase.SaveAssets();
            report.Append($"Settings: {SettingsPath}.");
            return report.ToString();
        }

        // Colour and opacity of one plant, box-filtered down to PackedSize, as RGBA PNG bytes.
        private static byte[] Pack(Plant plant, out Color averageLinear, out float coverage)
        {
            Color[] color = LoadPixels(plant.ColorFile, out int size);
            Color[] opacity = LoadPixels(plant.OpacityFile, out int opacitySize);
            if (size != opacitySize || size % PackedSize != 0)
            {
                throw new IOException($"{plant.ColorFile} and {plant.OpacityFile} must be squares of the same size, a multiple of {PackedSize}.");
            }

            int factor = size / PackedSize;
            float scale = 1f / (factor * factor);
            var pixels = new Color32[PackedSize * PackedSize];
            double sumR = 0d;
            double sumG = 0d;
            double sumB = 0d;
            int opaque = 0;

            for (int y = 0; y < PackedSize; y++)
            {
                for (int x = 0; x < PackedSize; x++)
                {
                    float r = 0f;
                    float g = 0f;
                    float b = 0f;
                    float a = 0f;
                    for (int sy = 0; sy < factor; sy++)
                    {
                        int row = (y * factor + sy) * size + x * factor;
                        for (int sx = 0; sx < factor; sx++)
                        {
                            Color c = color[row + sx];
                            r += c.r;
                            g += c.g;
                            b += c.b;
                            a += opacity[row + sx].r;
                        }
                    }

                    r *= scale;
                    g *= scale;
                    b *= scale;
                    a *= scale;
                    pixels[y * PackedSize + x] = new Color32(ToByte(r), ToByte(g), ToByte(b), ToByte(a));

                    if (a > 0.5f)
                    {
                        sumR += Mathf.GammaToLinearSpace(r);
                        sumG += Mathf.GammaToLinearSpace(g);
                        sumB += Mathf.GammaToLinearSpace(b);
                        opaque++;
                    }
                }
            }

            int count = Mathf.Max(opaque, 1);
            averageLinear = new Color((float)(sumR / count), (float)(sumG / count), (float)(sumB / count), 1f);
            coverage = opaque / (float)pixels.Length;

            if (plant.PaintStem)
            {
                PaintStemStrip(pixels, averageLinear);
            }

            var texture = new Texture2D(PackedSize, PackedSize, TextureFormat.RGBA32, false, false);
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

        // A strip of bark between the two columns of leaves, for the vine stems. Its colour is
        // set so that the shader's grading (which maps the leaf average to the tint) leaves a
        // dull brown; fibres run along the strip.
        private static void PaintStemStrip(Color32[] pixels, Color leafAverageLinear)
        {
            int left = FoliageAtlas.StemStripLeft * PackedSize / 2048;
            int right = FoliageAtlas.StemStripRight * PackedSize / 2048;
            float luminance = 0.2126f * leafAverageLinear.r + 0.7152f * leafAverageLinear.g + 0.0722f * leafAverageLinear.b;
            var bark = new Color(luminance * 0.95f, luminance * 0.62f, luminance * 0.42f);

            for (int x = left; x < right; x++)
            {
                float fibre = 0.8f + 0.4f * Mathf.PerlinNoise(x * 0.9f, 3.7f);
                for (int y = 0; y < PackedSize; y++)
                {
                    float knots = 0.75f + 0.5f * Mathf.PerlinNoise(x * 0.35f + 11.3f, y * 0.045f);
                    float shade = fibre * knots;
                    pixels[y * PackedSize + x] = new Color32(
                        ToByte(Mathf.LinearToGammaSpace(bark.r * shade)),
                        ToByte(Mathf.LinearToGammaSpace(bark.g * shade)),
                        ToByte(Mathf.LinearToGammaSpace(bark.b * shade)),
                        255);
                }
            }
        }

        private static bool ApplyPackedImport(string assetPath)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
            {
                return false;
            }

            string before = EditorJsonUtility.ToJson(importer);
            ApplyShared(importer);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;

            // Without this the leaves shrink with every mip level and distant ivy thins out and shimmers.
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = CoverageCutoff;
            return SaveIfChanged(importer, before);
        }

        private static bool ApplyNormalImport(string assetPath)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
            {
                return false;
            }

            string before = EditorJsonUtility.ToJson(importer);
            ApplyShared(importer);
            importer.textureType = TextureImporterType.NormalMap;
            return SaveIfChanged(importer, before);
        }

        private static void ApplyShared(TextureImporter importer)
        {
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = PackedSize;
            importer.crunchedCompression = false;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }

        private static bool SaveIfChanged(TextureImporter importer, string before)
        {
            if (EditorJsonUtility.ToJson(importer) == before)
            {
                return false;
            }

            importer.SaveAndReimport();
            return true;
        }

        // Reads an image file as it is stored (no colour conversion); 16-bit files keep their range.
        private static Color[] LoadPixels(string file, out int size)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(file), false))
                {
                    throw new IOException($"Cannot decode {file}.");
                }

                if (texture.width != texture.height)
                {
                    throw new IOException($"{file} is {texture.width} x {texture.height}; expected a square.");
                }

                size = texture.width;
                return texture.GetPixels();
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
        }
    }
}
