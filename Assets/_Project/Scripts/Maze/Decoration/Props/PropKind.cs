namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Everything the chamber dressing can put down. The first group are scanned models from
    /// <c>Models/Props</c> (their meshes and materials come from <see cref="PropSet"/>), the
    /// rest is generated from code.
    /// </summary>
    public enum PropKind
    {
        // ---- Scanned models ----

        /// <summary>Round boulder, about 1.3 x 1.8 x 1.0 m.</summary>
        Boulder = 0,

        /// <summary>Long, low boulder, about 2.5 x 1.2 x 0.9 m.</summary>
        BoulderLong = 1,

        /// <summary>Flat boulder, about 1.4 x 0.7 x 0.5 m.</summary>
        BoulderFlat = 2,

        /// <summary>Upright boulder, about 0.7 x 1.2 x 0.65 m.</summary>
        BoulderUpright = 3,

        /// <summary>Head-sized rock; decoration, no collider.</summary>
        Rock = 4,

        /// <summary>Hand-sized stone; decoration, no collider.</summary>
        Stone = 5,

        /// <summary>A row of five loose stones about a metre long; decoration, no collider.</summary>
        StoneRow = 6,

        /// <summary>A ring of stones around a fire.</summary>
        FirePit = 7,

        /// <summary>Small wooden crate, 0.83 x 0.41 x 0.35 m.</summary>
        Crate = 8,

        /// <summary>Large wooden crate, 1.17 x 0.53 x 0.46 m.</summary>
        CrateLarge = 9,

        Bucket = 10,

        OilLamp = 11,

        Lantern = 12,

        /// <summary>A short dead trunk standing upright, about 2 m.</summary>
        DeadTrunk = 13,

        Stump = 14,

        StumpWide = 15,

        /// <summary>A heap of dry branches.</summary>
        Branches = 16,

        /// <summary>A wooden step ladder, 1.33 m.</summary>
        Ladder = 17,

        /// <summary>A fallen tree trunk, about 4 m long and 1 m high.</summary>
        FallenTrunk = 18,

        // ---- Generated from code ----

        /// <summary>A block fallen from a wall: an irregular box or wedge drawn with the wall material.</summary>
        RubbleBlock = 32,

        /// <summary>A standing, leafless tree.</summary>
        DeadTree = 33,
    }
}
