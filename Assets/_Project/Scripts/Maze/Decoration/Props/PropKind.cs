namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Everything the chamber dressing can put down. The first groups are models from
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

        /// <summary>Small boulder, about 0.7 x 0.65 x 1.2 m.</summary>
        BoulderSmall = 3,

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

        // ---- Models scripted in Blender (Tools/blender/props) ----

        /// <summary>A riveted iron gibbet cage, 1.8 m, hanging on a chain from the top of a wall.</summary>
        Cage = 19,

        /// <summary>The gibbet cage lying on its side, dented, about 1.7 m long.</summary>
        CageFallen = 20,

        /// <summary>An iron fire basket on three legs, 0.97 m; burns like a fire pit when lit.</summary>
        Brazier = 21,

        /// <summary>A torch in a forged wall sconce; the back of the plate is against the wall, the torch leans out along +Z.</summary>
        WallTorch = 22,

        /// <summary>One metre of iron chain hanging from its top end; the next length goes exactly a metre lower.</summary>
        Chain = 23,

        /// <summary>Half a metre of chain ending in an open manacle, hanging from its top end.</summary>
        ChainManacle = 24,

        /// <summary>A blanket lying unrolled and rumpled on the ground, 1.9 x 0.75 m.</summary>
        Bedroll = 25,

        /// <summary>The blanket rolled and strapped, 0.73 m.</summary>
        BedrollRolled = 26,

        Femur = 27,

        Rib = 28,

        /// <summary>A small heap of eight bones.</summary>
        BonesPile = 29,

        /// <summary>A human skull without the jaw, facing +Z.</summary>
        Skull = 30,

        // ---- Generated from images (Models/Props/Generated, package H) ----

        /// <summary>
        /// The open stone curb of a well, 1.6 m across and 0.8 m high; still, dark water stands
        /// in its bore.
        /// </summary>
        Well = 31,

        /// <summary>A veiled figure on a round plinth, 3 m high, the plinth 2.4 m across; it faces +Z.</summary>
        Statue = 32,

        // ---- Camp goods (Poly Haven, CC0) ----

        /// <summary>An oak barrel with iron hoops, standing on its end.</summary>
        Barrel = 33,

        /// <summary>A small hammered metal pot with a handle: the camp's cooking pot.</summary>
        CookingPot = 34,

        /// <summary>A wood axe standing on its head, the handle up; it is leaned against a wall.</summary>
        Axe = 35,

        // ---- The Dead Forest (Poly Haven, CC0) ----

        /// <summary>
        /// A mound of earth with a knot of thick roots (root_cluster_01), 4.1 m long, 1.5 m
        /// high and 2.7 m deep: a root mass that heaved up the paving at a wall foot.
        /// </summary>
        RootMass = 36,

        /// <summary>A thin dead log lying along its x axis (dead_tree_trunk), 3 m long and 0.3 m thick: low enough to step over.</summary>
        ThinLog = 37,

        // ---- Generated from code ----

        /// <summary>
        /// A block fallen from a wall: one of the modelled pieces of masonry (Models/Props/rubble),
        /// turned and stretched to the planned box and merged with the other blocks of its fragment.
        /// </summary>
        RubbleBlock = 64,

        /// <summary>A standing, leafless tree.</summary>
        DeadTree = 65,

        /// <summary>A drum of a fallen column, lying along its x axis; merged like the rubble blocks.</summary>
        RubbleDrum = 66,

        /// <summary>
        /// Roots that crawl over the ground to a wall and climb its face or burst out of its
        /// joints and dive into the ground; the bark of the dead trees. Placed with +Z out of
        /// the wall and the origin at the wall foot; its scale is width along the wall, height
        /// reached and depth out from the wall, metres.
        /// </summary>
        WallRoots = 67,
    }
}
