using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Landmarks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Editor
{
    /// <summary>
    /// Draws a region from above: walls, chambers coloured by kind, the main route, dead
    /// ends, loot, enemy spawn points, the start, the four gates and the landmarks. Several
    /// adjoining regions of one world can be drawn into one picture, each exactly as the
    /// game generates it. North (the Beacon) is up.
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
        public static readonly Color32 TowerColor = new Color32(255, 255, 255, 255);
        public static readonly Color32 GreatTreeColor = new Color32(150, 92, 40, 255);

        /// <summary>Name of the picture of several regions in the Screenshots folder.</summary>
        public const string WorldMapFileName = "region-map-multi.png";

        private static readonly Color32 s_outline = new Color32(16, 16, 18, 255);
        private static readonly Color32 s_lowWall = new Color32(76, 78, 86, 255);
        private static readonly Color32 s_highWall = new Color32(30, 31, 36, 255);
        private static readonly Color32 s_boundaryWall = new Color32(10, 10, 12, 255);

        /// <summary>Colour of a chamber of the given kind on the map.</summary>
        /// <summary>The tint the floor of a region of a land gets on the map: grey-blue marsh, brown forest.</summary>
        public static Color32 GetLandColor(LandKind land)
        {
            switch (land)
            {
                case LandKind.MistyMarshes: return new Color32(150, 205, 215, 255);
                case LandKind.HunterQuarter: return new Color32(196, 101, 82, 255);
                case LandKind.DeadForest: return new Color32(222, 178, 128, 255);
                case LandKind.Popielisko: return new Color32(158, 152, 145, 255);
                case LandKind.BladeMury: return new Color32(238, 236, 228, 255);
                case LandKind.Glebia: return new Color32(38, 120, 140, 255);
                default: return new Color32(255, 255, 255, 255);
            }
        }

        // Floor under the standing water of a land that has it.
        private static readonly Color32 s_standingWater = new Color32(46, 92, 112, 255);

        private static Color32 Tint(Color32 color, Color32 tint)
        {
            return new Color32((byte)(color.r * tint.r / 255), (byte)(color.g * tint.g / 255), (byte)(color.b * tint.b / 255), color.a);
        }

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
            DrawRegion(region, new Canvas(pixels, width, height, pixelsPerMetre, 0f, 0f));
            return ToTexture(pixels, width, height, $"Region map {region.Seed}");
        }

        /// <summary>
        /// Renders a block of adjoining regions of one world to a new texture: columns x rows
        /// regions, the south-west one being <paramref name="first"/>. The caller destroys
        /// the texture. <paramref name="regions"/> receives the regions, row by row.
        /// </summary>
        public static Texture2D RenderWorld(int worldSeed, Vector2Int first, int columns, int rows, int pixelsPerMetre, List<RegionData> regions = null, RegionSettings settings = null)
        {
            pixelsPerMetre = Mathf.Clamp(pixelsPerMetre, 1, 8);
            columns = Mathf.Clamp(columns, 1, 8);
            rows = Mathf.Clamp(rows, 1, 8);

            Color32[] pixels = null;
            int width = 0;
            int height = 0;
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    RegionData region = RegionGenerator.Generate(worldSeed, first + new Vector2Int(column, row), settings);
                    regions?.Add(region);
                    if (pixels == null)
                    {
                        // Neighbours share their boundary wall, so regions repeat every pitch.
                        width = Mathf.CeilToInt((region.PitchX * (columns - 1) + region.SizeX) * pixelsPerMetre);
                        height = Mathf.CeilToInt((region.PitchZ * (rows - 1) + region.SizeZ) * pixelsPerMetre);
                        pixels = new Color32[width * height];
                    }

                    DrawRegion(region, new Canvas(pixels, width, height, pixelsPerMetre, column * region.PitchX, row * region.PitchZ));
                }
            }

            return ToTexture(pixels, width, height, $"World map {worldSeed}");
        }

        private static Texture2D ToTexture(Color32[] pixels, int width, int height, string name)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static void DrawRegion(RegionData region, Canvas canvas)
        {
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

            // Only the home region has a place where the player wakes.
            if (region.Coordinates == WorldLayout.Home)
            {
                Vector3 start = region.GetNodeCenter(region.StartNode);
                Vector3 facing = MazeDirections.ToVector3(region.StartFacing);
                canvas.FillDisc(start.x, start.z, 2.6f, s_outline);
                canvas.FillDisc(start.x, start.z, 2f, StartColor);
                canvas.FillDisc(start.x + facing.x * 3f, start.z + facing.z * 3f, 1f, StartColor);
            }

            for (int side = 0; side < MazeDirections.Count; side++)
            {
                Vector2Int tile = region.GetGateTile((MazeDirection)side);
                canvas.FillRect(MazeMetrics.TileMin(tile.x), MazeMetrics.TileMin(tile.y), MazeMetrics.TileMax(tile.x), MazeMetrics.TileMax(tile.y), GateColor);
                Vector3 gateNode = region.GetNodeCenter(region.GetGateNode((MazeDirection)side));
                canvas.FillDisc(gateNode.x, gateNode.z, 2.2f, s_outline);
                canvas.FillDisc(gateNode.x, gateNode.z, 1.6f, GateColor);
            }

            foreach (Landmark landmark in LandmarkPlanner.Plan(region))
            {
                Vector3 at = landmark.Position;
                if (landmark.IsTower)
                {
                    canvas.FillRect(at.x - 3.5f, at.z - 3.5f, at.x + 3.5f, at.z + 3.5f, s_outline);
                    canvas.FillRect(at.x - 2.5f, at.z - 2.5f, at.x + 2.5f, at.z + 2.5f, TowerColor);
                    if (landmark.Kind == LandmarkKind.BrokenTower)
                    {
                        canvas.FillRect(at.x, at.z, at.x + 2.5f, at.z + 2.5f, s_outline);
                    }
                }
                else
                {
                    canvas.FillDisc(at.x, at.z, 3.6f, s_outline);
                    canvas.FillDisc(at.x, at.z, 2.8f, GreatTreeColor);
                }
            }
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

        /// <summary>
        /// Draws columns x rows adjoining regions of a world, the home region in the middle of
        /// the bottom row so the way toward the Beacon runs up the picture, and writes it to
        /// <c>Screenshots/region-map-multi.png</c>. Returns a line with the file path and the
        /// figures of the regions, so it can be called from the shell.
        /// </summary>
        public static string ExportWorldPng(int worldSeed, int columns = 3, int rows = 4, int pixelsPerMetre = 1)
        {
            var watch = Stopwatch.StartNew();
            var regions = new List<RegionData>();
            var first = new Vector2Int(-(Mathf.Clamp(columns, 1, 8) / 2), 0);
            Texture2D texture = RenderWorld(worldSeed, first, columns, rows, pixelsPerMetre, regions);
            string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Screenshots", WorldMapFileName);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }

            string summary = string.Format(CultureInfo.InvariantCulture, "{0} | {1} ms | {2}", path, (int)watch.Elapsed.TotalMilliseconds, DescribeWorld(worldSeed, regions));
            Debug.Log("[RegionMap] " + summary);
            return summary;
        }

        /// <summary>One line with the figures of a block of regions.</summary>
        public static string DescribeWorld(int worldSeed, List<RegionData> regions)
        {
            int chambers = 0;
            int towers = 0;
            int trees = 0;
            float route = 0f;
            float shortest = float.MaxValue;
            float longest = 0f;
            var lands = new int[LandMap.Count];
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            foreach (RegionData region in regions)
            {
                chambers += region.Chambers.Count;
                lands[(int)region.Land]++;
                float length = (region.MainRoute.Count - 1) * MazeMetrics.NodePitch;
                route += length;
                shortest = Mathf.Min(shortest, length);
                longest = Mathf.Max(longest, length);
                min = Vector2Int.Min(min, region.Coordinates);
                max = Vector2Int.Max(max, region.Coordinates);
                foreach (Landmark landmark in LandmarkPlanner.Plan(region))
                {
                    if (landmark.IsTower)
                    {
                        towers++;
                    }
                    else
                    {
                        trees++;
                    }
                }
            }

            return string.Format(
                CultureInfo.InvariantCulture,
                "world seed {0}: {1} regions ({2},{3})..({4},{5}), {6} chambers, main routes {7:F0}..{8:F0} m ({9:F0} m on average), {10} towers, {11} great trees; lands: {12} overgrown, {13} marsh, {14} dead forest, {15} hunter quarter",
                worldSeed, regions.Count, min.x, min.y, max.x, max.y, chambers, shortest, longest, regions.Count > 0 ? route / regions.Count : 0f, towers, trees,
                lands[(int)LandKind.OvergrownWalls], lands[(int)LandKind.MistyMarshes], lands[(int)LandKind.DeadForest], lands[(int)LandKind.HunterQuarter]);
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
            int ppm = canvas.PixelsPerMetre;
            int firstX = Mathf.RoundToInt(canvas.OriginX * ppm);
            int firstY = Mathf.RoundToInt(canvas.OriginZ * ppm);
            int width = Mathf.Min(Mathf.CeilToInt(region.SizeX * ppm), canvas.Width - firstX);
            int height = Mathf.Min(Mathf.CeilToInt(region.SizeZ * ppm), canvas.Height - firstY);
            var tileOfColumn = new int[width];
            var tileOfRow = new int[height];
            for (int x = 0; x < width; x++)
            {
                tileOfColumn[x] = Mathf.Clamp(MazeMetrics.WorldToTile((x + 0.5f) / ppm), 0, region.TilesX - 1);
            }

            for (int y = 0; y < height; y++)
            {
                tileOfRow[y] = Mathf.Clamp(MazeMetrics.WorldToTile((y + 0.5f) / ppm), 0, region.TilesY - 1);
            }

            // The floor takes the tint of the region's land.
            Color32 landTint = GetLandColor(region.Land);
            Color32 corridorColor = Tint(CorridorColor, landTint);
            var chamberColors = new Color32[region.Chambers.Count];
            for (int i = 0; i < chamberColors.Length; i++)
            {
                chamberColors[i] = Tint(GetChamberColor(region.Chambers[i].Kind), landTint);
            }

            for (int y = 0; y < height; y++)
            {
                int ty = tileOfRow[y];
                for (int x = 0; x < width; x++)
                {
                    int tx = tileOfColumn[x];
                    Color32 color;
                    if (region.IsGateTile(tx, ty))
                    {
                        color = GateColor;
                    }
                    else if (region.IsFloorTile(tx, ty))
                    {
                        int chamber = region.GetChamberIndexAtTile(tx, ty);
                        color = chamber >= 0 ? chamberColors[chamber] : corridorColor;
                        if (region.Water != null && region.Water.IsFloodedTile(tx, ty))
                        {
                            color = Color32.Lerp(color, s_standingWater, 0.6f);
                        }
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

                    canvas.Pixels[(firstY + y) * canvas.Width + firstX + x] = color;
                }
            }
        }

        private static void DrawMainRoute(RegionData region, Canvas canvas)
        {
            const float halfWidth = 0.75f;

            // The route runs on through the gates it starts and ends at.
            if (region.MainRoute.Count > 0)
            {
                for (int side = 0; side < MazeDirections.Count; side++)
                {
                    Vector2Int node = region.GetGateNode((MazeDirection)side);
                    if (node == region.MainRoute[0] || node == region.MainRoute[region.MainRoute.Count - 1])
                    {
                        Vector2Int tile = region.GetGateTile((MazeDirection)side);
                        Vector3 a = region.GetNodeCenter(node);
                        Vector3 b = region.GetTileCenter(tile.x, tile.y);
                        Vector3 reach = (b - a).normalized * 1.5f;
                        b += reach;
                        canvas.FillRect(
                            Mathf.Min(a.x, b.x) - halfWidth, Mathf.Min(a.z, b.z) - halfWidth,
                            Mathf.Max(a.x, b.x) + halfWidth, Mathf.Max(a.z, b.z) + halfWidth, MainRouteColor);
                    }
                }
            }

            for (int i = 1; i < region.MainRoute.Count; i++)
            {
                Vector3 a = region.GetNodeCenter(region.MainRoute[i - 1]);
                Vector3 b = region.GetNodeCenter(region.MainRoute[i]);
                canvas.FillRect(
                    Mathf.Min(a.x, b.x) - halfWidth, Mathf.Min(a.z, b.z) - halfWidth,
                    Mathf.Max(a.x, b.x) + halfWidth, Mathf.Max(a.z, b.z) + halfWidth, MainRouteColor);
            }
        }

        // A pixel buffer addressed in metres of region space; the origin says where the region lies in the picture.
        private readonly struct Canvas
        {
            public readonly Color32[] Pixels;
            public readonly int Width;
            public readonly int Height;
            public readonly int PixelsPerMetre;
            public readonly float OriginX;
            public readonly float OriginZ;

            public Canvas(Color32[] pixels, int width, int height, int pixelsPerMetre, float originX, float originZ)
            {
                Pixels = pixels;
                Width = width;
                Height = height;
                PixelsPerMetre = pixelsPerMetre;
                OriginX = originX;
                OriginZ = originZ;
            }

            public void FillRect(float minX, float minZ, float maxX, float maxZ, Color32 color)
            {
                int x0 = Mathf.Max(0, Mathf.RoundToInt((minX + OriginX) * PixelsPerMetre));
                int y0 = Mathf.Max(0, Mathf.RoundToInt((minZ + OriginZ) * PixelsPerMetre));
                int x1 = Mathf.Min(Width, Mathf.RoundToInt((maxX + OriginX) * PixelsPerMetre));
                int y1 = Mathf.Min(Height, Mathf.RoundToInt((maxZ + OriginZ) * PixelsPerMetre));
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
                float cx = (centerX + OriginX) * PixelsPerMetre;
                float cy = (centerZ + OriginZ) * PixelsPerMetre;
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
