namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Builds a <see cref="RegionData"/> from a seed. Pure computation: no GameObjects, no
    /// UnityEngine.Random and nothing that needs the main thread, so it can run on a worker
    /// thread. The same seed and settings always give the same region.
    /// </summary>
    public static class RegionGenerator
    {
        private const int ChamberStream = 1;
        private const int MazeStream = 2;
        private const int GateStream = 3;
        private const int LoopStream = 4;

        /// <param name="seed">Seed of the region.</param>
        /// <param name="settings">Shape of the region; null for the defaults. The instance is copied.</param>
        public static RegionData Generate(int seed, RegionSettings settings = null)
        {
            settings = settings != null ? settings.Clone() : new RegionSettings();
            settings.Sanitize();

            var draft = new RegionDraft(seed, settings);

            // Each step draws from its own stream, so tuning one does not reshuffle the others.
            var chamberRng = new MazeRandom(seed, ChamberStream);
            ChamberPlacer.Place(draft, ref chamberRng);

            var mazeRng = new MazeRandom(seed, MazeStream);
            MazeCarver.Carve(draft, ref mazeRng);

            var gateRng = new MazeRandom(seed, GateStream);
            PlaceGate(draft, ref gateRng);

            var loopRng = new MazeRandom(seed, LoopStream);
            LoopCarver.Carve(draft, ref loopRng);

            RegionAnalyzer.Analyze(draft);
            PopulationPlanner.Plan(draft);
            TileRasterizer.Rasterize(draft);

            return new RegionData(draft);
        }

        // The gate sits on the north edge, somewhere in the middle half, on a corridor node.
        private static void PlaceGate(RegionDraft draft, ref MazeRandom rng)
        {
            int y = draft.NodesY - 1;
            int low = draft.NodesX / 4;
            int high = draft.NodesX - draft.NodesX / 4;
            int x = rng.Range(low, high);

            for (int offset = 0; offset < draft.NodesX; offset++)
            {
                int right = x + offset;
                if (right < draft.NodesX && draft.ChamberIndex[draft.NodeIndex(right, y)] < 0)
                {
                    x = right;
                    break;
                }

                int left = x - offset;
                if (left >= 0 && draft.ChamberIndex[draft.NodeIndex(left, y)] < 0)
                {
                    x = left;
                    break;
                }
            }

            draft.GateNode = new UnityEngine.Vector2Int(x, y);
        }
    }
}
