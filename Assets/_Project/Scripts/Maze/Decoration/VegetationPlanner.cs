using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration
{
    /// <summary>
    /// Decides what grows in a fragment: ivy on its walls, grass and ferns on its floor. The
    /// result depends only on the region and the settings, never on the order of the calls,
    /// and the planner touches no Unity object, so it may run on a worker thread (one planner
    /// per thread).
    /// </summary>
    public sealed class VegetationPlanner
    {
        private readonly RegionData _region;
        private readonly IvyPlanner _ivy;
        private readonly GroundCoverPlanner _groundCover;

        public VegetationPlanner(RegionData region, VegetationSettings settings = null)
        {
            _region = region ?? throw new System.ArgumentNullException(nameof(region));
            Settings = settings ?? VegetationSettings.Default;
            Field = new VegetationField(region, Settings);
            _ivy = new IvyPlanner(Field, Settings);
            _groundCover = new GroundCoverPlanner(Field, Settings);
        }

        public VegetationSettings Settings { get; }

        public VegetationField Field { get; }

        /// <summary>
        /// Plans the vegetation of one fragment. Pass a plan to refill it instead of
        /// allocating a new one.
        /// </summary>
        public FragmentVegetationPlan Plan(int fragmentX, int fragmentY, FragmentVegetationPlan plan = null)
        {
            if (plan == null)
            {
                plan = new FragmentVegetationPlan();
            }
            else
            {
                plan.Clear();
            }

            plan.Coordinates = new Vector2Int(fragmentX, fragmentY);
            RectInt tiles = _region.GetFragmentTileRange(fragmentX, fragmentY);
            _ivy.Plan(tiles, plan);
            _groundCover.Plan(tiles, plan);
            return plan;
        }
    }
}
