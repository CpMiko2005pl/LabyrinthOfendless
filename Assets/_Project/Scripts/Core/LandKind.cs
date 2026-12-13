namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// The lands of the labyrinth (DESIGN 3.5). A whole region belongs to one land; the land
    /// changes only at the gates. <see cref="LandMap"/> says which land a region is and what the
    /// player calls it.
    /// </summary>
    public enum LandKind
    {
        /// <summary>Grey stone, ivy and grass under a soft, clouded light: where the run starts.</summary>
        OvergrownWalls,

        /// <summary>Standing water, reeds and thick fog: one sees a dozen metres, hearing matters.</summary>
        MistyMarshes,

        /// <summary>Roots split the walls, dry trees stand in the corridors, leaves underfoot.</summary>
        DeadForest,

        /// <summary>Smoke, timber galleries and hunter camps on the walls.</summary>
        HunterQuarter,

        /// <summary>Soot-black walls, ash falling like snow and embers in the cracks; the cultists' land.</summary>
        Popielisko,

        /// <summary>Bleached white stone, bones and pale flowers in silence; the land of Ono.</summary>
        BladeMury,

        /// <summary>Black wet stone with glowing veins under a sky that is not ours; the deepest land.</summary>
        Glebia
    }
}
