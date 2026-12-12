using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// How likely the vegetation is to plant something tall at a point of a chamber floor, and
    /// how tall: the expected value of the grass and fern rules of
    /// <see cref="GroundCoverPlanner"/>, without its per-tuft dice. A solid prop lower than
    /// the plants around it would have grass and ferns growing through it, so the dressing
    /// keeps such props out of thick cover.
    /// </summary>
    public sealed class GroundCoverEstimate
    {
        private readonly RegionData _region;
        private readonly VegetationField _field;
        private readonly VegetationSettings _settings;

        public GroundCoverEstimate(RegionData region, VegetationSettings settings = null)
        {
            _region = region;
            _settings = settings ?? VegetationSettings.Default;
            _field = new VegetationField(region, _settings);
        }

        /// <summary>
        /// Chance (0..1) that a plant grows at the point and the height it would reach,
        /// metres. Both are zero in corridors, where the dressing never puts anything.
        /// </summary>
        public float Sample(float x, float z, out float height)
        {
            height = 0f;
            int tx = MazeMetrics.WorldToTile(x);
            int ty = MazeMetrics.WorldToTile(z);
            int chamberIndex = _region.GetChamberIndexAtTile(tx, ty);
            if (chamberIndex < 0 || !_region.IsFloorTile(tx, ty))
            {
                return 0f;
            }

            ChamberKind kind = _region.Chambers[chamberIndex].Kind;
            float wallDistance = _field.WallDistance(x, z, out Vector2 _);

            // Grass.
            float clump = _field.GrassClump(x, z, out float clumpSize);
            float inside = VegetationField.Smooth01(clump / 0.45f);
            float grass;
            float grassHeight;
            if (kind == ChamberKind.Garden)
            {
                float patchRegion = Mathf.Lerp(0.35f, 1f, VegetationField.Smooth01((_field.GrassPatch(x, z, 7f) - 0.3f) / 0.25f));
                grass = _settings.GardenFill * inside * patchRegion;
                grassHeight = _settings.GardenGrassHeight * Mathf.Lerp(0.5f, 1f, clumpSize) * Mathf.Lerp(0.55f, 1f, clump);
            }
            else
            {
                float patch = VegetationField.Smooth01((_field.GrassPatch(x, z, 8f) - 0.52f) / 0.12f) * ChamberGrass(kind);
                grass = patch * inside * 0.9f;
                grassHeight = _settings.PatchGrassHeight * Mathf.Lerp(0.5f, 1f, clumpSize) * Mathf.Lerp(0.55f, 1f, clump);
            }

            // Ferns at the shaded, damp wall foot, and out on the floor of a cistern.
            float fern = 0f;
            if (wallDistance >= _settings.FernWallMargin)
            {
                float openness = _field.GroundOpenness(x, z);
                float fernPatch = _field.FernPatch(x, z);
                if (wallDistance <= _settings.FernWallBand)
                {
                    float fit = (1f - openness) * 0.45f + _field.Moss(x, 0f, z) * 0.35f
                        + _field.Dampness(x, z, openness, chamberIndex) * 0.45f + fernPatch * 0.4f - 0.72f;
                    if (kind == ChamberKind.Garden)
                    {
                        fit += 0.1f;
                    }

                    fern = _settings.FernRate * VegetationField.Smooth01((fit - 0.32f) / 0.25f);
                }
                else if (kind == ChamberKind.Cistern)
                {
                    fern = 0.2f * VegetationField.Smooth01((fernPatch - 0.55f) / 0.15f);
                }
            }

            // Ferns grow in a cell four times the size of a grass cell, so a chance counts double.
            float fernWeight = Mathf.Min(1f, fern * 2f);
            if (fernWeight > grass)
            {
                height = _settings.FernSize * 0.6f;
                return fernWeight;
            }

            height = grassHeight;
            return grass;
        }

        // How readily grass breaks through the paving of a chamber; as in GroundCoverPlanner.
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
    }
}
