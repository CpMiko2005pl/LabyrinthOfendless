using UnityEngine;

namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Builds a <see cref="RegionData"/> from the world seed and the region's coordinates. Pure
    /// computation: no GameObjects, no UnityEngine.Random and nothing that needs the main
    /// thread, so it can run on a worker thread. The same input always gives the same region.
    /// </summary>
    public static class RegionGenerator
    {
        private const int ChamberStream = 1;
        private const int MazeStream = 2;
        private const int LoopStream = 4;

        /// <summary>Generates the home region of a world: the one in which the player wakes.</summary>
        /// <param name="seed">Seed of the world.</param>
        /// <param name="settings">Shape of the region; null for the defaults. The instance is copied.</param>
        public static RegionData Generate(int seed, RegionSettings settings = null)
        {
            return Generate(seed, WorldLayout.Home, settings);
        }

        /// <summary>
        /// Generates one region of a world. The result depends only on the world seed, the
        /// coordinates and the settings, never on which regions were generated before.
        /// </summary>
        /// <param name="worldSeed">Seed of the world.</param>
        /// <param name="coordinates">Which region; see <see cref="WorldLayout"/>.</param>
        /// <param name="settings">Shape of every region of the world; null for the defaults. The instance is copied.</param>
        public static RegionData Generate(int worldSeed, Vector2Int coordinates, RegionSettings settings = null)
        {
            return Generate(worldSeed, coordinates, 0, settings);
        }

        /// <summary>
        /// Generates one version of a region (the Shift rebuilds regions far behind the player).
        /// The result depends only on the world seed, the coordinates, the version and the
        /// settings; the gates in its walls are the same for every version.
        /// </summary>
        /// <param name="worldSeed">Seed of the world.</param>
        /// <param name="coordinates">Which region; see <see cref="WorldLayout"/>.</param>
        /// <param name="version">How many times the region has been rebuilt; 0 for the first layout.</param>
        /// <param name="settings">Shape of every region of the world; null for the defaults. The instance is copied.</param>
        public static RegionData Generate(int worldSeed, Vector2Int coordinates, int version, RegionSettings settings = null)
        {
            settings = settings != null ? settings.Clone() : new RegionSettings();
            settings.Sanitize();

            var draft = new RegionDraft(worldSeed, coordinates, settings, version);
            int seed = draft.Seed;

            // The way onward is the gate in the north wall.
            draft.GateNode = draft.Gates[(int)MazeDirection.North];

            // Each step draws from its own stream, so tuning one does not reshuffle the others.
            var chamberRng = new MazeRandom(seed, ChamberStream);
            ChamberPlacer.Place(draft, ref chamberRng);

            var mazeRng = new MazeRandom(seed, MazeStream);
            MazeCarver.Carve(draft, ref mazeRng);

            var loopRng = new MazeRandom(seed, LoopStream);
            LoopCarver.Carve(draft, ref loopRng);

            RegionAnalyzer.Analyze(draft);
            if (draft.Chambers.Count > 0)
                draft.Chambers[draft.Chambers.Count - 1].ValidateAnomaly(draft);
            PopulationPlanner.Plan(draft);
            TileRasterizer.Rasterize(draft);

            var region = new RegionData(draft);
            region.Water = Lands.RegionWater.Plan(region);
            return region;
        }
    }
}
