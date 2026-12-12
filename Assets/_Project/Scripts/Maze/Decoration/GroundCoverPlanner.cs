using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Plants grass tufts and ferns on the floor tiles of a fragment. Gardens fill with tall,
    /// uneven grass; other chambers get patches and a fringe along the walls; corridors only
    /// get tufts in a narrow strip at the wall foot, more in corners and dead ends, so the
    /// paved middle stays clear. Ferns keep to the wall foot where it is shaded, mossy and
    /// damp, and spread over cisterns.
    /// </summary>
    internal sealed class GroundCoverPlanner
    {
        private const float ToUnit24 = 1f / 16777216f;
        private const float ToUnit16 = 1f / 65536f;
        private const int CellsPerTileKey = 32;

        private readonly VegetationField _field;
        private readonly RegionData _region;
        private readonly VegetationSettings _settings;

        public GroundCoverPlanner(VegetationField field, VegetationSettings settings)
        {
            _field = field;
            _region = field.Region;
            _settings = settings;
        }

        public void Plan(RectInt tiles, FragmentVegetationPlan plan)
        {
            for (int ty = tiles.yMin; ty < tiles.yMax; ty++)
            {
                for (int tx = tiles.xMin; tx < tiles.xMax; tx++)
                {
                    // The floor of a gateway is shared with the neighbouring region and stays bare.
                    if (_region.IsFloorTile(tx, ty) && !_region.IsBoundaryTile(tx, ty))
                    {
                        PlanGrass(tx, ty, plan);
                        PlanFerns(tx, ty, plan);
                    }
                }
            }
        }

        private void PlanGrass(int tx, int ty, FragmentVegetationPlan plan)
        {
            int chamberIndex = _region.GetChamberIndexAtTile(tx, ty);
            ChamberKind kind = chamberIndex >= 0 ? _region.Chambers[chamberIndex].Kind : ChamberKind.Start;
            bool corridor = chamberIndex < 0;
            bool garden = !corridor && kind == ChamberKind.Garden;
            bool deadEnd = (tx & 1) == 1 && (ty & 1) == 1 && _region.IsDeadEnd(tx >> 1, ty >> 1);

            float x0 = MazeMetrics.TileMin(tx);
            float z0 = MazeMetrics.TileMin(ty);
            int columns = Mathf.Max(1, Mathf.RoundToInt(MazeMetrics.TileSize(tx) / _settings.GrassCell));
            int rows = Mathf.Max(1, Mathf.RoundToInt(MazeMetrics.TileSize(ty) / _settings.GrassCell));
            float cellX = MazeMetrics.TileSize(tx) / columns;
            float cellZ = MazeMetrics.TileSize(ty) / rows;

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    uint hash = MazeHash.Hash(_field.GrassSeed, tx * CellsPerTileKey + column, ty * CellsPerTileKey + row);
                    float x = x0 + (column + 0.1f + 0.8f * (hash & 0xFFFF) * ToUnit16) * cellX;
                    float z = z0 + (row + 0.1f + 0.8f * (hash >> 16) * ToUnit16) * cellZ;

                    float wallDistance = _field.WallDistance(x, z, out Vector2 away);
                    if (wallDistance < _settings.GrassWallMargin)
                    {
                        continue;
                    }

                    // Nothing grows in a cistern's pool but a few blades along its shore.
                    if (_field.IsUnderWater(x, z, chamberIndex, 0.25f))
                    {
                        continue;
                    }

                    // The paved middle of a corridor is never planted, whatever the noise says.
                    if (corridor && wallDistance > _settings.GrassWallBand)
                    {
                        continue;
                    }

                    uint pick = MazeHash.Hash(_field.GrassSeed, unchecked((int)hash), 0x54554654);
                    float roll = (pick >> 8) * ToUnit24;
                    float vary = (pick & 0xFF) * (1f / 255f);

                    float chance;
                    float height;
                    int cards;
                    float spread;

                    if (corridor)
                    {
                        float near = 1f - VegetationField.Smooth01((wallDistance - _settings.GrassWallMargin) / (_settings.GrassWallBand - _settings.GrassWallMargin));
                        float openness = _region.GetSkyOpenness(tx, ty);
                        float noise = _field.GrassPatch(x, z, 6f) + (deadEnd ? 0.15f : 0f) + (openness - 0.25f) * 0.35f
                            + (_field.WallsWithin(x, z, 1f) >= 2 ? 0.12f : 0f);
                        float tall = VegetationField.Smooth01((_field.GrassHeightNoise(x, z) - 0.25f) / 0.5f);
                        chance = near * VegetationField.Smooth01((noise - 0.54f) / 0.18f) * 0.6f;
                        height = _settings.CorridorGrassHeight * Mathf.Lerp(0.4f, 1f, tall) * Mathf.Lerp(0.7f, 1f, near);
                        cards = 2 + (int)(pick % 2u);
                        spread = 0.05f + 0.06f * vary;
                    }
                    else
                    {
                        // Grass grows in clumps: thick and tall in the middle of one, thin at its
                        // rim, bare ground between. A garden is nearly all clumps, with low grass
                        // in the gaps; elsewhere only the clumps that a slow noise lets through.
                        float clump = _field.GrassClump(x, z, out float clumpSize);
                        float inside = VegetationField.Smooth01(clump / 0.45f);

                        if (garden)
                        {
                            float region = Mathf.Lerp(0.35f, 1f, VegetationField.Smooth01((_field.GrassPatch(x, z, 7f) - 0.3f) / 0.25f));
                            float tallChance = _settings.GardenFill * inside * region;
                            if (roll < tallChance)
                            {
                                chance = 1f;
                                height = _settings.GardenGrassHeight * Mathf.Lerp(0.5f, 1f, clumpSize) * Mathf.Lerp(0.55f, 1f, clump);
                                cards = 4 + (int)(pick % 3u);
                                spread = 0.1f + 0.08f * vary;
                            }
                            else
                            {
                                // Low grass between the clumps.
                                chance = tallChance + _settings.GardenUndergrowth;
                                height = 0.22f + 0.2f * vary;
                                cards = 3;
                                spread = 0.1f;
                            }
                        }
                        else
                        {
                            float patch = VegetationField.Smooth01((_field.GrassPatch(x, z, 8f) - 0.52f) / 0.12f) * ChamberGrass(kind);
                            float fringe = wallDistance < 1.3f
                                ? (1f - VegetationField.Smooth01((wallDistance - 0.15f) / 1.15f))
                                    * VegetationField.Smooth01((_field.GrassPatch(x, z, 5f) - 0.42f) / 0.2f) * 0.6f
                                : 0f;
                            float clumped = patch * inside * 0.9f;
                            chance = Mathf.Max(clumped, fringe);
                            height = clumped >= fringe
                                ? _settings.PatchGrassHeight * Mathf.Lerp(0.5f, 1f, clumpSize) * Mathf.Lerp(0.55f, 1f, clump)
                                : _settings.PatchGrassHeight * 0.55f;
                            cards = 2 + (int)(pick % 3u);
                            spread = 0.08f + 0.08f * vary;
                        }
                    }

                    if (roll >= chance || plan.GrassCards + cards > _settings.MaxGrassCardsPerFragment)
                    {
                        continue;
                    }

                    height *= 0.8f + 0.25f * vary;
                    plan.GrassTufts.Add(new GroundPlant(new Vector3(x, 0f, z), height, cards, spread, pick,
                        _field.GroundOpenness(x, z), away, wallDistance, chamberIndex));
                    plan.GrassCards += cards;
                }
            }
        }

        // How readily grass breaks through the paving of a chamber.
        private static float ChamberGrass(ChamberKind kind)
        {
            switch (kind)
            {
                case ChamberKind.Courtyard: return 0.75f;
                case ChamberKind.Rubble: return 0.85f;
                case ChamberKind.Cistern: return 0.8f;
                case ChamberKind.Camp: return 0.45f;
                default: return 0.35f;
            }
        }

        private void PlanFerns(int tx, int ty, FragmentVegetationPlan plan)
        {
            int chamberIndex = _region.GetChamberIndexAtTile(tx, ty);
            ChamberKind? kind = chamberIndex >= 0 ? _region.Chambers[chamberIndex].Kind : (ChamberKind?)null;
            bool cistern = kind == ChamberKind.Cistern;

            float x0 = MazeMetrics.TileMin(tx);
            float z0 = MazeMetrics.TileMin(ty);
            int columns = Mathf.Max(1, Mathf.RoundToInt(MazeMetrics.TileSize(tx) / _settings.FernCell));
            int rows = Mathf.Max(1, Mathf.RoundToInt(MazeMetrics.TileSize(ty) / _settings.FernCell));
            float cellX = MazeMetrics.TileSize(tx) / columns;
            float cellZ = MazeMetrics.TileSize(ty) / rows;

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    if (plan.Ferns.Count >= _settings.MaxFernsPerFragment)
                    {
                        return;
                    }

                    uint hash = MazeHash.Hash(_field.FernSeed, tx * CellsPerTileKey + column, ty * CellsPerTileKey + row);
                    float x = x0 + (column + 0.1f + 0.8f * (hash & 0xFFFF) * ToUnit16) * cellX;
                    float z = z0 + (row + 0.1f + 0.8f * (hash >> 16) * ToUnit16) * cellZ;

                    float wallDistance = _field.WallDistance(x, z, out Vector2 away);
                    if (wallDistance < _settings.FernWallMargin)
                    {
                        continue;
                    }

                    // Nothing grows in a cistern's pool but a few blades along its shore.
                    if (_field.IsUnderWater(x, z, chamberIndex, -0.3f))
                    {
                        continue;
                    }

                    bool atWall = wallDistance <= _settings.FernWallBand;
                    if (!atWall && !cistern)
                    {
                        continue;
                    }

                    float openness = _field.GroundOpenness(x, z);
                    float patch = _field.FernPatch(x, z);
                    float chance;
                    if (atWall)
                    {
                        float fit = (1f - openness) * 0.45f + _field.Moss(x, 0f, z) * 0.35f
                            + _field.Dampness(x, z, openness, chamberIndex) * 0.45f + patch * 0.4f - 0.72f;
                        if (kind == ChamberKind.Garden)
                        {
                            fit += 0.1f;
                        }

                        chance = _settings.FernRate * VegetationField.Smooth01((fit - 0.32f) / 0.25f);
                    }
                    else
                    {
                        // Out on the floor of a cistern, in groups.
                        chance = 0.2f * VegetationField.Smooth01((patch - 0.55f) / 0.15f);
                    }

                    uint pick = MazeHash.Hash(_field.FernSeed, unchecked((int)hash), 0x46524E44);
                    if ((pick >> 8) * ToUnit24 >= chance)
                    {
                        continue;
                    }

                    float vary = (pick & 0xFF) * (1f / 255f);
                    int fronds = 7 + (int)(pick % 4u);
                    plan.Ferns.Add(new GroundPlant(new Vector3(x, 0f, z), _settings.FernSize * (0.55f + 0.45f * vary), fronds, 0.03f, pick,
                        openness, away, wallDistance, chamberIndex));
                    plan.FernFronds += fronds;
                }
            }
        }
    }
}
