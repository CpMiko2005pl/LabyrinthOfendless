using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Step 6 of generation: turns the node graph into the tile grid. Marks floor and wall
    /// tiles, gives every wall tile a height and every floor tile a measure of how much sky
    /// it sees. The outermost strips are the boundary walls shared with the neighbouring
    /// regions; they are solid except for the four gate tiles, and both neighbours rasterise
    /// them alike.
    /// </summary>
    internal static class TileRasterizer
    {
        private const int HeightSalt = 0x48454947;
        private const float OpennessStep = 1f;

        /// <summary>Sky openness of the floor under a gateway: the same in both regions that share it.</summary>
        public const float GateOpenness = 0.1f;

        /// <summary>Sky openness of the floor of a hideout and its doorway, under the roof.</summary>
        public const float HideoutOpenness = 0.12f;

        // Eight directions around a floor tile, unit length.
        private static readonly float[] s_rayX = { 1f, 0.70710678f, 0f, -0.70710678f, -1f, -0.70710678f, 0f, 0.70710678f };
        private static readonly float[] s_rayZ = { 0f, 0.70710678f, 1f, 0.70710678f, 0f, -0.70710678f, -1f, -0.70710678f };

        public static void Rasterize(RegionDraft draft)
        {
            MarkFloor(draft);
            ComputeWallHeights(draft);
            ComputeSkyOpenness(draft);
        }

        private static void MarkFloor(RegionDraft draft)
        {
            int tilesX = draft.TilesX;
            int tilesY = draft.TilesY;
            var floor = new bool[tilesX * tilesY];

            for (int ty = 1; ty < tilesY - 1; ty++)
            {
                for (int tx = 1; tx < tilesX - 1; tx++)
                {
                    bool oddX = (tx & 1) != 0;
                    bool oddY = (ty & 1) != 0;
                    if (oddX && oddY)
                    {
                        floor[ty * tilesX + tx] = true;
                    }
                    else if (!oddX && oddY)
                    {
                        floor[ty * tilesX + tx] = draft.IsOpen(tx / 2 - 1, ty / 2, MazeDirection.East);
                    }
                    else if (oddX)
                    {
                        floor[ty * tilesX + tx] = draft.IsOpen(tx / 2, ty / 2 - 1, MazeDirection.North);
                    }
                }
            }

            // A pillar disappears only when all four slabs around it are open.
            for (int ty = 2; ty < tilesY - 1; ty += 2)
            {
                for (int tx = 2; tx < tilesX - 1; tx += 2)
                {
                    int index = ty * tilesX + tx;
                    floor[index] = floor[index - 1] && floor[index + 1] && floor[index - tilesX] && floor[index + tilesX];
                }
            }

            // The gateways through the boundary walls.
            for (int side = 0; side < MazeDirections.Count; side++)
            {
                Vector2Int tile = GateTile(draft.Gates[side], (MazeDirection)side);
                floor[tile.y * tilesX + tile.x] = true;
            }

            draft.Floor = floor;
        }

        /// <summary>The boundary tile a gate opens, for the node that stands at it.</summary>
        public static Vector2Int GateTile(Vector2Int node, MazeDirection side)
        {
            return new Vector2Int(
                MazeMetrics.NodeToTile(node.x) + MazeDirections.Dx(side),
                MazeMetrics.NodeToTile(node.y) + MazeDirections.Dy(side));
        }

        private static void ComputeWallHeights(RegionDraft draft)
        {
            RegionSettings settings = draft.Settings;
            int tilesX = draft.TilesX;
            int tilesY = draft.TilesY;
            var heights = new float[tilesX * tilesY];
            int seed = MazeHash.Combine(draft.Seed, HeightSalt);
            float scale = 1f / settings.WallHeightNoiseScale;

            for (int ty = 0; ty < tilesY; ty++)
            {
                for (int tx = 0; tx < tilesX; tx++)
                {
                    int index = ty * tilesX + tx;
                    if (draft.Floor[index])
                    {
                        continue;
                    }

                    if (tx == 0 || ty == 0 || tx == tilesX - 1 || ty == tilesY - 1)
                    {
                        heights[index] = settings.BoundaryWallHeight;
                    }
                    else
                    {
                        float noise = MazeHash.Fractal2(seed, MazeMetrics.TileCenter(tx) * scale, MazeMetrics.TileCenter(ty) * scale, 2);

                        // Two octaves of value noise crowd around the middle; stretch them out.
                        noise = Mathf.Clamp01((noise - 0.5f) * 1.7f + 0.5f);
                        float height = Mathf.Lerp(settings.MinWallHeight, settings.MaxWallHeight, noise);
                        height = Mathf.Round(height / settings.WallHeightStep) * settings.WallHeightStep;
                        heights[index] = Mathf.Clamp(height, settings.MinWallHeight, settings.MaxWallHeight);
                    }
                }
            }

            draft.WallHeight = heights;
        }

        // The room of a hideout (a cell tile) or its doorway (the edge tile toward the open side).
        private static bool IsHideoutTile(RegionDraft draft, bool[] hideout, int tx, int ty)
        {
            bool oddX = (tx & 1) == 1;
            bool oddY = (ty & 1) == 1;
            if (oddX && oddY)
            {
                return hideout[draft.NodeIndex(tx >> 1, ty >> 1)];
            }

            if (oddX == oddY)
            {
                return false;
            }

            int ax = oddX ? tx >> 1 : (tx >> 1) - 1;
            int ay = oddX ? (ty >> 1) - 1 : ty >> 1;
            int bx = tx >> 1;
            int by = ty >> 1;
            return (draft.InBounds(ax, ay) && hideout[draft.NodeIndex(ax, ay)])
                || (draft.InBounds(bx, by) && hideout[draft.NodeIndex(bx, by)]);
        }

        // For every floor tile, look in eight directions for the nearest wall. A wall of
        // height h at distance d hides the sky up to the angle atan(h / d); the visible share
        // of a cosine-weighted sky in that direction is d^2 / (d^2 + h^2).
        private static void ComputeSkyOpenness(RegionDraft draft)
        {
            RegionSettings settings = draft.Settings;
            int tilesX = draft.TilesX;
            int tilesY = draft.TilesY;
            var openness = new float[tilesX * tilesY];

            // Tile boundaries fall on whole metres, so a per-metre lookup replaces the division.
            int metresX = Mathf.RoundToInt(MazeMetrics.TileMax(tilesX - 1));
            int metresY = Mathf.RoundToInt(MazeMetrics.TileMax(tilesY - 1));
            var tileOfMetreX = new int[metresX];
            var tileOfMetreY = new int[metresY];
            for (int m = 0; m < metresX; m++)
            {
                tileOfMetreX[m] = MazeMetrics.WorldToTile(m + 0.5f);
            }

            for (int m = 0; m < metresY; m++)
            {
                tileOfMetreY[m] = MazeMetrics.WorldToTile(m + 0.5f);
            }

            int steps = Mathf.CeilToInt(settings.SkyOpennessRange / OpennessStep);

            bool[] hideout = null;
            if (draft.Hideouts.Count > 0)
            {
                hideout = new bool[draft.NodeCount];
                foreach (Vector2Int node in draft.Hideouts)
                {
                    hideout[draft.NodeIndex(node.x, node.y)] = true;
                }
            }

            for (int ty = 0; ty < tilesY; ty++)
            {
                for (int tx = 0; tx < tilesX; tx++)
                {
                    int index = ty * tilesX + tx;
                    if (!draft.Floor[index])
                    {
                        openness[index] = 1f;
                        continue;
                    }

                    if (tx == 0 || ty == 0 || tx == tilesX - 1 || ty == tilesY - 1)
                    {
                        openness[index] = GateOpenness;
                        continue;
                    }

                    // A hideout is roofed: its room and doorway see no sky.
                    if (hideout != null && IsHideoutTile(draft, hideout, tx, ty))
                    {
                        openness[index] = HideoutOpenness;
                        continue;
                    }

                    float centerX = MazeMetrics.TileCenter(tx);
                    float centerZ = MazeMetrics.TileCenter(ty);
                    float sum = 0f;

                    for (int ray = 0; ray < s_rayX.Length; ray++)
                    {
                        float visible = 1f;
                        for (int step = 1; step <= steps; step++)
                        {
                            float distance = step * OpennessStep;
                            int mx = (int)(centerX + s_rayX[ray] * distance);
                            int mz = (int)(centerZ + s_rayZ[ray] * distance);
                            float height;
                            if (mx < 0 || mz < 0 || mx >= metresX || mz >= metresY)
                            {
                                height = settings.BoundaryWallHeight;
                            }
                            else
                            {
                                int hit = tileOfMetreY[mz] * tilesX + tileOfMetreX[mx];
                                if (draft.Floor[hit])
                                {
                                    continue;
                                }

                                height = draft.WallHeight[hit];
                            }

                            // The wall face lies about half a step before the sample that hit it.
                            float reach = distance - OpennessStep * 0.5f;
                            visible = reach * reach / (reach * reach + height * height);
                            break;
                        }

                        sum += visible;
                    }

                    openness[index] = sum / s_rayX.Length;
                }
            }

            draft.SkyOpenness = openness;
        }
    }
}
