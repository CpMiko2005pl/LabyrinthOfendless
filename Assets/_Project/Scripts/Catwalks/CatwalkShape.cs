using LabyrinthOfEndless.Maze.Generation;

namespace LabyrinthOfEndless.Catwalks
{
    /// <summary>
    /// Measures of the catwalks, shared by the planner, the runtime and the asset builder. They follow
    /// gpt3's deck models (Tools/blender/props/hunter_quarter.py: deck(.22), 4.02 x 1.6 m, rails at
    /// ±0.7 m) and the catwalk modules of Tools/blender/props/catwalks.py.
    /// </summary>
    public static class CatwalkShape
    {
        /// <summary>The middle of a deck lies this far inside the wall face (the dressing's offset).</summary>
        public const float DeckInset = 0.27f;

        /// <summary>Top of the planks above the crown the deck stands on.</summary>
        public const float SurfaceRise = 0.27f;

        /// <summary>Clear width between the rails.</summary>
        public const float WalkWidth = 1.3f;

        /// <summary>Width over the planks.</summary>
        public const float DeckWidth = 1.6f;

        /// <summary>Thickness of the collider and NavMesh source of a deck.</summary>
        public const float DeckThickness = 0.12f;

        /// <summary>Length of a slab and of a pillar along the wall.</summary>
        public const float SlabLength = MazeMetrics.CellSize;
        public const float PillarLength = MazeMetrics.WallThickness;

        /// <summary>A broken-off deck can be walked to this far short of its ragged end.</summary>
        public const float BrokenShort = 1.1f;

        /// <summary>The foot of a ladder stands this far out from the wall face; its top leans on the deck's edge.</summary>
        public const float LadderBase = 1.05f;
        public const float LadderTopOut = 0.62f;

        /// <summary>Width of a ladder across its rails.</summary>
        public const float LadderWidth = 0.62f;

        /// <summary>A climber waits this far in front of the ladder's foot.</summary>
        public const float LadderApproach = 0.55f;
    }
}
