using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The basin of a cistern and the water in it, in region metres: a rectangle on the 2 m
    /// lattice of the ground, sunk into the floor of the chamber. From the rim inward come a
    /// coping of dressed stone level with the floor, then <see cref="Steps"/> steps down, each
    /// <see cref="StepHeight"/> high and <see cref="StepDepth"/> deep, then the flat bottom
    /// <see cref="Depth"/> below the floor. The water stands a little below the coping, so it
    /// covers the steps and the bottom.
    /// <para>
    /// The ground mesh (FragmentMeshBuilder), the water surface (<see cref="WaterMeshBuilder"/>),
    /// the vegetation, the dressing and the tests all read the shape from here.
    /// </para>
    /// </summary>
    public sealed class WaterPool
    {
        /// <summary>Height of the water surface relative to the floor of the chamber, metres (below it).</summary>
        public const float SurfaceHeight = -0.08f;

        /// <summary>Width of the coping: the dry band of dressed stone inside the rim, metres.</summary>
        public const float CopingWidth = 0.5f;

        /// <summary>Number of steps from the coping down to the bottom.</summary>
        public const int Steps = 3;

        /// <summary>Height of one step, metres. The player and the enemies walk it without climbing.</summary>
        public const float StepHeight = 0.2f;

        /// <summary>Depth of a tread, metres.</summary>
        public const float StepDepth = 0.5f;

        /// <summary>How far the bottom lies below the floor of the chamber, metres.</summary>
        public const float Depth = Steps * StepHeight;

        /// <summary>Deepest water, metres.</summary>
        public const float MaxWaterDepth = Depth + SurfaceHeight;

        /// <summary>Chambers at least this wide keep a broad shore around the basin, metres.</summary>
        private const float BroadShoreSize = 22f;

        public WaterPool(int chamber, Vector2 min, Vector2 max, int seed)
        {
            Chamber = chamber;
            Min = min;
            Max = max;
            Seed = seed;
        }

        /// <summary>
        /// The pool of a cistern, decided by the chamber alone so the ground, the vegetation
        /// and the dressing agree without knowing each other; null for any other chamber or
        /// one too small. The basin is centred in the chamber, 2 m from its walls (4 m in the
        /// larger chambers), so its rim runs along lines of the ground lattice.
        /// </summary>
        public static WaterPool ForChamber(Generation.RegionData region, Generation.Chamber chamber)
        {
            if (chamber.Kind != Generation.ChamberKind.Cistern)
            {
                return null;
            }

            var min = new Vector2(chamber.WorldMin.x, chamber.WorldMin.z);
            var max = new Vector2(chamber.WorldMax.x, chamber.WorldMax.z);
            Vector2 size = max - min;
            float inset = Mathf.Min(size.x, size.y) >= BroadShoreSize ? 4f : 2f;
            min += new Vector2(inset, inset);
            max -= new Vector2(inset, inset);

            // Room for the coping and the steps on both sides and some bottom between them.
            if (max.x - min.x < 6f || max.y - min.y < 6f)
            {
                return null;
            }

            return new WaterPool(chamber.Index, min, max, Generation.MazeHash.Combine(region.Seed, 0x504F4F4C + chamber.Index));
        }

        public int Chamber { get; }

        /// <summary>Lower corner of the rim of the basin.</summary>
        public Vector2 Min { get; }

        /// <summary>Upper corner of the rim of the basin.</summary>
        public Vector2 Max { get; }

        public int Seed { get; }

        public Vector2 Center => (Min + Max) * 0.5f;

        /// <summary>Lower corner of the water: the rim taken in by the coping.</summary>
        public Vector2 WaterMin => Min + new Vector2(CopingWidth, CopingWidth);

        /// <summary>Upper corner of the water.</summary>
        public Vector2 WaterMax => Max - new Vector2(CopingWidth, CopingWidth);

        /// <summary>
        /// Signed distance from a point to the rim of the basin, metres: positive inside it
        /// (coping included), negative on the floor of the chamber around it.
        /// </summary>
        public float RimDistance(Vector2 point)
        {
            float inside = Mathf.Min(Mathf.Min(point.x - Min.x, Max.x - point.x), Mathf.Min(point.y - Min.y, Max.y - point.y));
            if (inside >= 0f)
            {
                return inside;
            }

            float dx = Mathf.Max(Mathf.Max(Min.x - point.x, point.x - Max.x), 0f);
            float dy = Mathf.Max(Mathf.Max(Min.y - point.y, point.y - Max.y), 0f);
            return -Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// Signed distance from a point to the edge of the water, metres: positive where
        /// there is water, negative on the coping and on the floor around the basin.
        /// </summary>
        public float ShoreDistance(Vector2 point)
        {
            return RimDistance(point) - CopingWidth;
        }

        /// <summary>
        /// Height of the ground at a point relative to the floor of the chamber, metres: 0
        /// around the basin and on its coping, down to -<see cref="Depth"/> on its bottom.
        /// </summary>
        public float FloorHeight(Vector2 point)
        {
            return StepLevel(RimDistance(point)) * -StepHeight;
        }

        /// <summary>Depth of the water at a point, metres; 0 where there is none.</summary>
        public float WaterDepth(Vector2 point)
        {
            return Mathf.Max(0f, SurfaceHeight - FloorHeight(point));
        }

        /// <summary>
        /// How many steps down the ground is at a distance inside the rim: 0 outside and on
        /// the coping, <see cref="Steps"/> on the bottom.
        /// </summary>
        public static int StepLevel(float rimDistance)
        {
            if (rimDistance < CopingWidth)
            {
                return 0;
            }

            return Mathf.Min(Steps, 1 + Mathf.FloorToInt((rimDistance - CopingWidth) / StepDepth));
        }
    }
}
