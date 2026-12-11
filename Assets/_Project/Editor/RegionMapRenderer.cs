using System.Diagnostics;
using System.Globalization;
using System.IO;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Editor
{
    /// <summary>
    /// Draws a region from above: walls, chambers coloured by kind, the main route, dead
    /// ends, loot, enemy spawn points, the start and the gate. North (the Beacon) is up.
    /// </summary>
    public static class RegionMapRenderer
    {
        public const int DefaultPixelsPerMetre = 2;

        public static readonly Color32 CorridorColor = new Color32(214, 208, 196, 255);
        public static readonly Color32 MainRouteColor = new Color32(226, 60, 200, 255);
        public static readonly Color32 DeadEndColor = new Color32(52, 76, 170, 255);
        public static readonly Color32 LootColor = new Color32(250, 214, 40, 255);
        public static readonly Color32 EnemyColor = new Color32(222, 40, 40, 255);
        public static readonly Color32 StartColor = new Color32(30, 190, 80, 255);
        public static readonly Color32 GateColor = new Color32(0, 228, 232, 255);

        private static readonly Color32 s_outline = new Color32(16, 16, 18, 255);
        private static readonly Color32 s_lowWall = new Color32(76, 78, 86, 255);
        private static readonly Color32 s_highWall = new Color32(30, 31, 36, 255);
        private static readonly Color32 s_boundaryWall = new Color32(10, 10, 12, 255);

        /// <summary>Colour of a chamber of the given kind on the map.</summary>
        public static Color32 GetChamberColor(ChamberKind kind)
        {
            switch (kind)
            {
                case ChamberKind.Start: return new Color32(150, 232, 170, 255);
                case ChamberKind.Courtyard: return new Color32(236, 218, 158, 255);
                case ChamberKind.Garden: return new Color32(136, 198, 112, 255);
                case ChamberKind.Rubble: return new Color32(178, 142, 122, 255);
                case ChamberKind.Cistern: return new Color32(112, 164, 222, 255);
                case ChamberKind.Camp: return new Color32(240, 160, 84, 255);
                default: return CorridorColor;
            }
        }

        /// <summary>Renders a region to a new texture. The caller destroys the texture.</summary>
        public static Texture2D Render(RegionData region, int pixelsPerMetre = DefaultPixelsPerMetre)
        {
            pixelsPerMetre = Mathf.Clamp(pixelsPerMetre, 1, 8);
            int width = Mathf.CeilToInt(region.SizeX * pixelsPerMetre);
            int height = Mathf.CeilToInt(region.SizeZ * pixelsPerMetre);
            var pixels = new Color32[width * height];
            var canvas = new Canvas(pixels, width, height, pixelsPerMetre);

            DrawTiles(region, canvas);
            DrawMainRoute(region, canvas);

            foreach (Vector2Int node in region.DeadEnds)
            {
                Vector3 center = region.GetNodeCenter(node);
                canvas.FillRect(center.x - 0.75f, center.z - 0.75f, center.x + 0.75f, center.z + 0.75f, DeadEndColor);
            }

            foreach (Vector2Int node in region.LootNodes)
            {
                Vector3 center = region.GetNodeCenter(node);
                canvas.FillDisc(center.x, center.z, 1f, LootColor);
            }

            foreach (Vector2Int node in region.EnemySpawnNodes)
            {
                Vector3 center = region.GetNodeCenter(node);
                canvas.FillDisc(center.x, center.z, 2.4f, s_outline);
                canvas.FillDisc(center.x, center.z, 1.7f, EnemyColor);
            }

            Vector3 start = region.GetNodeCenter(region.StartNode);
            Vector3 facing = MazeDirections.ToVector3(region.StartFacing);
            canvas.FillDisc(start.x, start.z, 2.6f, s_outline);
            canvas.FillDisc(start.x, start.z, 2f, StartColor);
            canvas.FillDisc(start.x + facing.x * 3f, start.z + facing.z * 3f, 1f, StartColor);

            Vector3 gate = region.GetTileCenter(region.GateTile.x, region.GateTile.y);
            canvas.FillRect(gate.x - 2f, gate.z - 1f, gate.x + 2f, gate.z + 1f, GateColor);
            Vector3 gateNode = region.GetNodeCenter(region.GateNode);
            canvas.FillDisc(gateNode.x, gateNode.z, 2.6f, s_outline);
            canvas.FillDisc(gateNode.x, gateNode.z, 2f, GateColor);

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = $"Region map {region.Seed}",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>
        /// Generates the region of a seed and writes its map to
        /// <c>Screenshots/region-map-&lt;seed&gt;.png</c> in the project folder. Returns a line
        /// with the file path and the region's figures, so it can be called from the shell.
        /// </summary>
        public static string ExportPng(int seed)
        {
            var watch = Stopwatch.StartNew();
            RegionData region = RegionGenerator.Generate(seed);
            double milliseconds = watch.Elapsed.TotalMilliseconds;

            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Screenshots");
            string path = Path.Combine(folder, $"region-map-{seed}.png");
            ExportPng(region, path);

            string summary = string.Format(CultureInfo.InvariantCulture, "{0} | generated in {1:F1} ms | {2}", path, milliseconds, Describe(region));
            Debug.Log("[RegionMap] " + summary);
            return summary;
        }

        /// <summary>Writes the map of a region to a PNG file.</summary>
        public static void ExportPng(RegionData region, string path, int pixelsPerMetre = DefaultPixelsPerMetre)
        {
            Texture2D texture = Render(region, pixelsPerMetre);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        /// <summary>One line with the figures of a region.</summary>
        public static string Describe(RegionData region)
        {
            int doors = 0;
            foreach (Chamber chamber in region.Chambers)
            {
                doors += chamber.Doors.Count;
            }

            float nearestEnemy = region.EnemySpawnNodes.Count > 0 ? region.GetPathDistance(region.EnemySpawnNodes[0]) : 0f;
            return string.Format(
                CultureInfo.InvariantCulture,
                "seed {0}: {1} x {2} nodes, {3} chambers with {4} doors, dead ends {5} -> {6}, main route {7} m, {8} enemy spawns (nearest {9} m away), {10} loot nodes",
                region.Seed, region.NodesX, region.NodesY, region.Chambers.Count, doors, region.DeadEndCountBeforeLoops, region.DeadEnds.Count,
                (region.MainRoute.Count - 1) * MazeMetrics.NodePitch, region.EnemySpawnNodes.Count, nearestEnemy, region.LootNodes.Count);
        }

        private static void DrawTiles(RegionData region, Canvas canvas)
        {
            RegionSettings settings = region.Settings;
            var tileOfColumn = new int[canvas.Width];
            var tileOfRow = new int[canvas.Height];
            for (int x = 0; x < canvas.Width; x++)
            {
                tileOfColumn[x] = Mathf.Clamp(MazeMetrics.WorldToTile((x + 0.5f) / canvas.PixelsPerMetre), 0, region.TilesX - 1);
            }

            for (int y = 0; y < canvas.Height; y++)
            {
                tileOfRow[y] = Mathf.Clamp(MazeMetrics.WorldToTile((y + 0.5f) / canvas.PixelsPerMetre), 0, region.TilesY - 1);
            }

            var chamberColors = new Color32[region.Chambers.Count];
            for (int i = 0; i < chamberColors.Length; i++)
            {
                chamberColors[i] = GetChamberColor(region.Chambers[i].Kind);
            }

            for (int y = 0; y < canvas.Height; y++)
            {
                int ty = tileOfRow[y];
                for (int x = 0; x < canvas.Width; x++)
                {
                    int tx = tileOfColumn[x];
                    Color32 color;
                    if (region.IsFloorTile(tx, ty))
                    {
                        int chamber = region.GetChamberIndexAtTile(tx, ty);
                        color = chamber >= 0 ? chamberColors[chamber] : CorridorColor;
                    }
                    else
                    {
                        float wallHeight = region.GetWallHeight(tx, ty);
                        if (wallHeight > settings.MaxWallHeight)
                        {
                            color = s_boundaryWall;
                        }
                        else
                        {
                            float t = Mathf.InverseLerp(settings.MinWallHeight, settings.MaxWallHeight, wallHeight);
                            color = Color32.Lerp(s_lowWall, s_highWall, t);
                        }
                    }

                    canvas.Pixels[y * canvas.Width + x] = color;
                }
            }
        }

        private static void DrawMainRoute(RegionData region, Canvas canvas)
        {
            const float halfWidth = 0.75f;
            for (int i = 1; i < region.MainRoute.Count; i++)
            {
                Vector3 a = region.GetNodeCenter(region.MainRoute[i - 1]);
                Vector3 b = region.GetNodeCenter(region.MainRoute[i]);
                canvas.FillRect(
                    Mathf.Min(a.x, b.x) - halfWidth, Mathf.Min(a.z, b.z) - halfWidth,
                    Mathf.Max(a.x, b.x) + halfWidth, Mathf.Max(a.z, b.z) + halfWidth, MainRouteColor);
            }
        }

        // A pixel buffer addressed in metres.
        private readonly struct Canvas
        {
            public readonly Color32[] Pixels;
            public readonly int Width;
            public readonly int Height;
            public readonly int PixelsPerMetre;

            public Canvas(Color32[] pixels, int width, int height, int pixelsPerMetre)
            {
                Pixels = pixels;
                Width = width;
                Height = height;
                PixelsPerMetre = pixelsPerMetre;
            }

            public void FillRect(float minX, float minZ, float maxX, float maxZ, Color32 color)
            {
                int x0 = Mathf.Max(0, Mathf.RoundToInt(minX * PixelsPerMetre));
                int y0 = Mathf.Max(0, Mathf.RoundToInt(minZ * PixelsPerMetre));
                int x1 = Mathf.Min(Width, Mathf.RoundToInt(maxX * PixelsPerMetre));
                int y1 = Mathf.Min(Height, Mathf.RoundToInt(maxZ * PixelsPerMetre));
                for (int y = y0; y < y1; y++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        Pixels[y * Width + x] = color;
                    }
                }
            }

            public void FillDisc(float centerX, float centerZ, float radius, Color32 color)
            {
                float cx = centerX * PixelsPerMetre;
                float cy = centerZ * PixelsPerMetre;
                float r = radius * PixelsPerMetre;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r));
                int x1 = Mathf.Min(Width - 1, Mathf.CeilToInt(cx + r));
                int y1 = Mathf.Min(Height - 1, Mathf.CeilToInt(cy + r));
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x + 0.5f - cx;
                        float dy = y + 0.5f - cy;
                        if (dx * dx + dy * dy <= r * r)
                        {
                            Pixels[y * Width + x] = color;
                        }
                    }
                }
            }
        }
    }
}
