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

        // ---- Roots bursting the walls (Tools/blender/props/wall_roots.py) ----
        // Each is a breach in the masonry with roots growing out of it: blocks pushed out of
        // the face round a dark gap, roots down the face, over the floor and under heaved
        // paving, fallen blocks at the foot. Placed with +Z out of the wall and the origin at
        // the middle of the wall foot; x along the wall.

        /// <summary>A breach at chest height, three roots down the face; about 3.2 m along the wall, 2.3 m high, 1.8 m out.</summary>
        RootsNarrow = 38,

        /// <summary>A wide breach at 2 m, three roots fanning out; about 4.5 x 3.1 m, 2.1 m out.</summary>
        RootsWide = 39,

        /// <summary>A breach at the foot, two thick roots bursting out level with the floor and heaving it; 3.5 x 1.6 m, 2.3 m out.</summary>
        RootsLow = 40,

        /// <summary>A breach at 3 m with roots hanging the whole height of the face; 3.2 x 4.1 m, 1.7 m out.</summary>
        RootsHigh = 41,

        /// <summary>The great root mass of a chamber: a torn wall and five trunk-thick roots; 7.1 x 3.6 m, 3.8 m out. Solid.</summary>
        RootsMass = 42,

        // ---- Standing dead trees (image to model, Models/Props/Generated/dead_trees) ----
        // Each stands with its pivot at the foot of the trunk; the crown is uneven, so the
        // planner turns and squeezes it to fit (PropCatalog.GetCrown). Solid at the trunk.

        /// <summary>A dead oak, 8 m high, a broad crown 7.4 x 5.8 m (dead_oak).</summary>
        DeadOak = 43,

        /// <summary>A smaller dead oak with a limb broken off, 6.6 m high, crown 5.5 x 4.8 m (dead_oak_b).</summary>
        DeadOakSmall = 44,

        /// <summary>A slender dead ash, 7 m high, crown 3.8 x 4.1 m (dead_ash).</summary>
        DeadAsh = 45,

        /// <summary>A tall dead ash, 8.5 m high, crown 4.6 x 3.8 m (dead_ash_b).</summary>
        DeadAshTall = 46,

        // Hunter Quarter: three levels of detail per model.
        HunterScaffold = 47,
        HunterLowScaffold = 48,
        HunterWalk = 49,
        HunterBend = 50,
        HunterBreak = 51,
        HunterStandard = 52,
        HunterDrape = 53,
        HunterStakes = 54,
        HunterTrophies = 55,
        HunterWatch = 56,
        HunterStores = 57,

        // ---- Popielisko (Tools/blender/props/popielisko.py, Models/Props/Popielisko) ----
        // Charred timber, ash drifts and glowing ember beds; three levels of detail per model.

        /// <summary>Three charred rafters leaning on a wall, feet about 1.2 m out, tops at 2.7 m (BeamLean).</summary>
        AshBeamLean = 58,

        /// <summary>Charred beams lying flat where a roof fell (BeamFallen); low, stepped over, not solid.</summary>
        AshBeamFallen = 59,

        /// <summary>A small drift of ash against a wall (AshDriftSmall); decoration, no collider.</summary>
        AshDriftSmall = 60,

        AshDriftMedium = 61,

        AshDriftLarge = 62,

        /// <summary>A wandering fissure of embers under an ash crust (EmberStrip); emissive, never a light.</summary>
        AshEmberStrip = 63,

        /// <summary>A smouldering ash mound with crack branches from a hot centre (EmberPile); emissive, never a light. Added in the second look pass, hence the number after GĹ‚Ä™bia's.</summary>
        AshEmberPile = 90,

        /// <summary>A cracked hearth patch: two crossing ember fissures under tilted crust plates (EmberFissure); emissive, never a light.</summary>
        AshEmberFissure = 91,

        /// <summary>A burnt handcart, its bed full of ash (BurntCart). Solid.</summary>
        AshBurntCart = 64,

        /// <summary>A burnt table, a fallen stool and a drawer (BurntFurniture). Solid.</summary>
        AshBurntFurniture = 65,

        /// <summary>A scorched stump with charred roots (ScorchedStump). Solid, small.</summary>
        AshScorchedStump = 66,

        /// <summary>A scorched fallen trunk (FallenTrunkScorched); low enough to step over.</summary>
        AshFallenTrunk = 67,

        /// <summary>The cultists' iron brazier with an ember bed (CultBrazier); burns like a brazier when lit.</summary>
        AshCultBrazier = 68,

        /// <summary>A burnt door frame with a door hanging in it (GateFrameBurnt); the opening stays passable, so not solid.</summary>
        AshGateFrame = 69,

        // ---- Blade Mury (Tools/blender/props/blade_mury.py, Models/Props/BladeMury) ----
        // Bleached bone piles, an ossuary panel set into the wall face, pale flowers,
        // sarcophagi, a shrine stele, chalk drifts and cloth strips; three levels of
        // detail per model. Pivot on the ground in the middle; the panel, the stele and
        // the cloth have their back in the model's XZ origin plane, front toward +Z.

        /// <summary>A small heap of bleached bones (BonePileSmall); decoration, no collider.</summary>
        BladeBonePileSmall = 70,

        BladeBonePileMedium = 71,

        /// <summary>The large bone heap with a skeleton in it (BonePileLarge); not a separate prop.</summary>
        BladeBonePileLarge = 72,

        /// <summary>Skulls and bones set into a white stone panel (OssuaryPanel); stands flush on a wall face, the wall gives the collision.</summary>
        BladeOssuaryPanel = 73,

        /// <summary>A tuft of pale flowers on crossed alpha cards (PaleFlowers); rigid, no wind data, no collider.</summary>
        BladePaleFlowers = 74,

        /// <summary>A closed white stone sarcophagus (SarcophagusClosed). Solid.</summary>
        BladeSarcophagusClosed = 75,

        /// <summary>An open sarcophagus with its lid on the ground in front of it (SarcophagusOpen). Solid.</summary>
        BladeSarcophagusOpen = 76,

        /// <summary>A shrine stele with a shallow relief of a veiled figure (ShrineStele). Solid.</summary>
        BladeShrineStele = 77,

        /// <summary>A drift of chalk and bone dust against a wall (DustDrift); decoration, no collider.</summary>
        BladeDustDrift = 78,

        /// <summary>Strips of pale cloth hanging from a beam on a wall face (ClothStrips); frozen geometry, no collider.</summary>
        BladeClothStrips = 79,

        // ---- Glebia (Tools/blender/props/glebia.py, Models/Props/Glebia) ----
        // Black obsidian shards and spikes, a veined monolith, fragments hanging over
        // the wall tops, a cracked arch to nowhere and discs of black water; three
        // levels of detail per model. Pivot on the ground in the middle, except the
        // floating cluster, whose pivot is in its middle. The numbers follow Blade
        // Mury (the sheet's proposed 58-63/67 were taken by Popielisko and Blade Mury).

        /// <summary>A small obsidian shard at a wall foot (ShardSmall); decoration, no collider.</summary>
        GlebiaShardSmall = 83,

        /// <summary>A man-high obsidian shard (Shard). Solid at its base, always at a wall.</summary>
        GlebiaShard = 84,

        /// <summary>A cluster of black spikes (SpikeCluster). Solid, only its middle spike.</summary>
        GlebiaSpikeCluster = 85,

        /// <summary>A black monolith with glowing veins (Monolith), its face toward the room. Solid.</summary>
        GlebiaMonolith = 86,

        /// <summary>Broken fragments hanging still over the wall tops (FloatingCluster); no collider, out of reach.</summary>
        GlebiaFloating = 87,

        /// <summary>A cracked arch standing against a wall, leading nowhere (CrackedArch). Solid.</summary>
        GlebiaArch = 88,

        /// <summary>A flat disc of black water (BlackPool); shallow, no collider, does not slow the walker.</summary>
        GlebiaPool = 89,

        // Second look (muse26): the fractured-obsidian variants, three silhouettes
        // each for the spike cluster and the monolith, appended after 93 (90-93 belong to muse25/muse27) so no
        // existing kind moves.

        /// <summary>Spikes fanning from one knotted base (SpikeFan). Solid, only its middle spike.</summary>
        GlebiaSpikeFan = 94,

        /// <summary>Snapped stumps and a fallen spike (SpikeBroken). Solid, only its middle spike.</summary>
        GlebiaSpikeBroken = 95,

        /// <summary>A leaning broken monolith (MonolithLean). Solid.</summary>
        GlebiaMonolithLean = 96,

        /// <summary>A monolith split down its height (MonolithSplit). Solid.</summary>
        GlebiaMonolithSplit = 97,

        // ---- Generated from code ----

        /// <summary>
        /// A block fallen from a wall: one of the modelled pieces of masonry (Models/Props/rubble),
        /// turned and stretched to the planned box and merged with the other blocks of its fragment.
        /// </summary>
        RubbleBlock = 80,

        /// <summary>A standing, leafless tree.</summary>
        DeadTree = 81,

        /// <summary>A drum of a fallen column, lying along its x axis; merged like the rubble blocks.</summary>
        RubbleDrum = 82,

        // ---- Blade Mury ossuary variants (muse27) ----
        // Appended after every existing number so no kind renumbers. Same worn
        // frame and footprint rules as BladeOssuaryPanel (73), different niches.

        /// <summary>Ossuary variant of wide shelves of long bones with a skull row on top (OssuaryPanelB).</summary>
        BladeOssuaryPanelB = 92,

        /// <summary>Ossuary variant with a full skeleton lying in the wide bottom loculus (OssuaryPanelC).</summary>
        BladeOssuaryPanelC = 93,
    }
}
