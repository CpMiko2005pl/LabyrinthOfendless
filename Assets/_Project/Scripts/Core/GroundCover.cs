namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// What lies on the floor at a place, as <see cref="WorldGround.CoverAt"/> reports it. It
    /// says nothing about grass or bare soil (the footsteps find those themselves); it tells
    /// the lands apart where they change how a step sounds.
    /// </summary>
    public enum GroundCover
    {
        /// <summary>The stone floor of the labyrinth: slabs, cobbles, packed dirt and grass.</summary>
        Paving = 0,

        /// <summary>A thick layer of dry leaves (the Dead Forest): loud steps.</summary>
        LeafLitter = 1,

        /// <summary>Standing water or a cistern (<see cref="WorldWater.IsInWater"/>).</summary>
        Water = 2,

        /// <summary>A carpet of ash (Popielisko): steps are muffled, but every print stays visible.</summary>
        Ash = 3,
    }
}
