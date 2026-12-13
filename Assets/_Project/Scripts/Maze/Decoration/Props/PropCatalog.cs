using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// What the planner knows about each kind of prop without loading a mesh: its size (as
    /// Tools/Labyrinth/Build Prop Set measured it, x by height by z, before scaling), how deep
    /// it sinks into the ground, how its collider is fitted and whether it is solid. A test
    /// keeps these sizes in step with the built prop set.
    /// </summary>
    public static class PropCatalog
    {
        public readonly struct Entry
        {
            public Entry(Vector3 size, float sink, bool solid, bool castsShadows, Vector2 colliderShrink, float cullScreenSize)
            {
                Size = size;
                Sink = sink;
                Solid = solid;
                CastsShadows = castsShadows;
                ColliderShrink = colliderShrink;
                CullScreenSize = cullScreenSize;
            }

            /// <summary>Size of the model's bounds in metres: x, height, z.</summary>
            public Vector3 Size { get; }

            /// <summary>Share of the height that goes into the ground.</summary>
            public float Sink { get; }

            public bool Solid { get; }

            public bool CastsShadows { get; }

            /// <summary>Share of the bounds the box collider keeps: x is across (x and z), y is the height.</summary>
            public Vector2 ColliderShrink { get; }

            /// <summary>Screen height share below which the prop is no longer drawn.</summary>
            public float CullScreenSize { get; }
        }

        private static readonly Vector2 s_fullBox = new Vector2(1f, 1f);

        // Measured by PropSetBuilder; see the report of Tools/Labyrinth/Build Prop Set.
        public static Entry Get(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.Boulder: return new Entry(new Vector3(1.28f, 1.00f, 1.83f), 0.12f, true, true, new Vector2(0.82f, 0.9f), 0.012f);
                case PropKind.BoulderLong: return new Entry(new Vector3(2.53f, 0.88f, 1.23f), 0.12f, true, true, new Vector2(0.82f, 0.9f), 0.012f);
                case PropKind.BoulderFlat: return new Entry(new Vector3(1.36f, 0.53f, 0.75f), 0.1f, true, true, new Vector2(0.82f, 0.9f), 0.012f);
                case PropKind.BoulderSmall: return new Entry(new Vector3(0.68f, 0.65f, 1.21f), 0.1f, true, true, new Vector2(0.82f, 0.9f), 0.012f);
                case PropKind.Rock: return new Entry(new Vector3(0.17f, 0.14f, 0.32f), 0.15f, false, false, s_fullBox, 0.02f);
                case PropKind.Stone: return new Entry(new Vector3(0.15f, 0.07f, 0.09f), 0.15f, false, false, s_fullBox, 0.03f);
                case PropKind.StoneRow: return new Entry(new Vector3(1.02f, 0.08f, 0.11f), 0.15f, false, false, s_fullBox, 0.02f);
                case PropKind.FirePit: return new Entry(new Vector3(1.45f, 0.39f, 1.43f), 0.05f, true, true, new Vector2(0.9f, 1f), 0.008f);
                case PropKind.Crate: return new Entry(new Vector3(0.83f, 0.35f, 0.41f), 0f, true, true, s_fullBox, 0.01f);
                case PropKind.CrateLarge: return new Entry(new Vector3(1.17f, 0.46f, 0.53f), 0f, true, true, s_fullBox, 0.01f);
                case PropKind.Bucket: return new Entry(new Vector3(0.37f, 0.55f, 0.34f), 0f, true, true, new Vector2(0.9f, 0.85f), 0.012f);
                case PropKind.OilLamp: return new Entry(new Vector3(0.22f, 0.80f, 0.22f), 0f, false, false, s_fullBox, 0.015f);
                case PropKind.Lantern: return new Entry(new Vector3(0.22f, 0.53f, 0.23f), 0f, false, false, s_fullBox, 0.015f);
                case PropKind.DeadTrunk: return new Entry(new Vector3(0.31f, 1.99f, 0.27f), 0.02f, true, true, new Vector2(0.9f, 1f), 0.008f);
                case PropKind.Stump: return new Entry(new Vector3(1.43f, 0.57f, 1.59f), 0.03f, true, true, new Vector2(0.6f, 1f), 0.01f);
                case PropKind.StumpWide: return new Entry(new Vector3(1.52f, 0.52f, 1.39f), 0.03f, true, true, new Vector2(0.6f, 1f), 0.01f);
                case PropKind.Branches: return new Entry(new Vector3(1.06f, 0.34f, 1.30f), 0f, true, true, new Vector2(0.85f, 0.8f), 0.01f);
                case PropKind.Ladder: return new Entry(new Vector3(0.96f, 1.33f, 0.50f), 0f, true, true, new Vector2(0.9f, 1f), 0.01f);
                case PropKind.FallenTrunk: return new Entry(new Vector3(4.05f, 1.06f, 1.06f), 0.08f, true, true, new Vector2(0.9f, 0.85f), 0.006f);
                case PropKind.Cage: return new Entry(new Vector3(0.63f, 1.79f, 0.63f), 0f, true, true, new Vector2(0.85f, 1f), 0.008f);
                case PropKind.CageFallen: return new Entry(new Vector3(1.72f, 0.60f, 0.64f), 0.04f, true, true, new Vector2(0.9f, 0.9f), 0.008f);
                case PropKind.Brazier: return new Entry(new Vector3(0.77f, 0.97f, 0.80f), 0f, true, true, new Vector2(0.6f, 1f), 0.008f);
                case PropKind.WallTorch: return new Entry(new Vector3(0.12f, 0.54f, 0.31f), 0f, false, false, s_fullBox, 0.008f);
                case PropKind.Chain: return new Entry(new Vector3(0.05f, 1.03f, 0.05f), 0f, false, false, s_fullBox, 0.01f);
                case PropKind.ChainManacle: return new Entry(new Vector3(0.13f, 0.52f, 0.05f), 0f, false, false, s_fullBox, 0.01f);
                // Too flat to cast a shadow worth its cost; a fire's grazing shadow would darken the whole blanket.
                case PropKind.Bedroll: return new Entry(new Vector3(1.92f, 0.11f, 0.75f), 0f, false, false, s_fullBox, 0.012f);
                case PropKind.BedrollRolled: return new Entry(new Vector3(0.73f, 0.19f, 0.21f), 0f, false, false, s_fullBox, 0.015f);
                case PropKind.Femur: return new Entry(new Vector3(0.45f, 0.07f, 0.11f), 0.1f, false, false, s_fullBox, 0.02f);
                case PropKind.Rib: return new Entry(new Vector3(0.17f, 0.05f, 0.15f), 0.1f, false, false, s_fullBox, 0.03f);
                case PropKind.BonesPile: return new Entry(new Vector3(0.39f, 0.12f, 0.46f), 0.05f, false, false, s_fullBox, 0.02f);
                case PropKind.Skull: return new Entry(new Vector3(0.15f, 0.17f, 0.21f), 0.08f, false, false, s_fullBox, 0.025f);
                case PropKind.Well: return new Entry(new Vector3(1.60f, 0.80f, 1.60f), 0.02f, true, true, new Vector2(0.88f, 1f), 0.006f);

                // The box collider keeps inside the round plinth's corners.
                case PropKind.Statue: return new Entry(new Vector3(2.43f, 3.00f, 2.43f), 0.01f, true, true, new Vector2(0.78f, 1f), 0.004f);
                case PropKind.Barrel: return new Entry(new Vector3(0.74f, 0.87f, 0.76f), 0.01f, true, true, new Vector2(0.9f, 1f), 0.01f);
                case PropKind.CookingPot: return new Entry(new Vector3(0.37f, 0.11f, 0.30f), 0.01f, false, true, s_fullBox, 0.025f);
                case PropKind.Axe: return new Entry(new Vector3(0.05f, 0.70f, 0.23f), 0f, false, false, s_fullBox, 0.03f);

                // The root mound sinks a little into the litter; its collider keeps to the solid middle.
                case PropKind.RootMass: return new Entry(new Vector3(4.12f, 1.51f, 2.69f), 0.12f, true, true, new Vector2(0.72f, 0.7f), 0.005f);
                case PropKind.ThinLog: return new Entry(new Vector3(3.05f, 0.29f, 0.28f), 0.2f, false, true, s_fullBox, 0.012f);

                // Roots bursting the walls: the size is the model's bounds, which start
                // RootPieceInWall behind the wall face. Low enough to step over, except the
                // great mass, whose collider keeps to its trunk-thick middle.
                case PropKind.RootsNarrow: return new Entry(new Vector3(3.24f, 2.23f, 2.18f), 0f, false, true, s_fullBox, 0.006f);
                case PropKind.RootsWide: return new Entry(new Vector3(4.44f, 3.10f, 2.49f), 0f, false, true, s_fullBox, 0.006f);
                case PropKind.RootsLow: return new Entry(new Vector3(3.57f, 1.50f, 2.67f), 0f, false, true, s_fullBox, 0.006f);
                case PropKind.RootsHigh: return new Entry(new Vector3(3.73f, 4.14f, 2.10f), 0f, false, true, s_fullBox, 0.006f);
                case PropKind.RootsMass: return new Entry(new Vector3(7.07f, 3.55f, 4.29f), 0f, true, true, new Vector2(0.55f, 0.45f), 0.004f);

                // Standing dead trees: the size is the model's bounds (crown and all) from its
                // pivot at the trunk foot; the collider is a capsule round the trunk (TrunkRadius).
                case PropKind.HunterScaffold: return new Entry(new Vector3(4.02f, 9.35f, 1.98f), 0f, true, true, s_fullBox, 0.005f);
                case PropKind.HunterLowScaffold: return new Entry(new Vector3(4.02f, 5.35f, 1.97f), 0f, true, true, s_fullBox, 0.005f);
                case PropKind.HunterWalk: return new Entry(new Vector3(4.02f, 1.65f, 1.68f), 0f, false, true, s_fullBox, 0.005f);
                case PropKind.HunterBend: return new Entry(new Vector3(4.02f, 1.65f, 2.85f), 0f, false, true, s_fullBox, 0.005f);
                case PropKind.HunterBreak: return new Entry(new Vector3(4.07f, 2.49f, 1.71f), 0f, false, true, s_fullBox, 0.005f);
                case PropKind.HunterStandard: return new Entry(new Vector3(1.7f, 3.98f, 0.43f), 0f, false, true, s_fullBox, 0.005f);
                case PropKind.HunterDrape: return new Entry(new Vector3(1.7f, 2.45f, 0.4f), 0f, false, true, s_fullBox, 0.005f);
                case PropKind.HunterStakes: return new Entry(new Vector3(3.31f, 1.68f, 1.05f), 0f, true, true, s_fullBox, 0.005f);
                case PropKind.HunterTrophies: return new Entry(new Vector3(2.44f, 2.21f, 0.9f), 0f, true, true, s_fullBox, 0.005f);
                case PropKind.HunterWatch: return new Entry(new Vector3(2.01f, 2.11f, 1.79f), 0f, true, true, s_fullBox, 0.005f);
                case PropKind.HunterStores: return new Entry(new Vector3(2.64f, 2.34f, 1.83f), 0f, true, true, s_fullBox, 0.005f);

                // Popielisko, sizes measured by Build Prop Set. The fallen beams and trunk
                // lie low and are stepped over; the drifts and the ember bed are ground
                // dressing without a collider; the gate frame's opening must stay passable,
                // so it claims no box either.
                case PropKind.AshBeamLean: return new Entry(new Vector3(3.59f, 2.86f, 2.36f), 0f, true, true, new Vector2(0.7f, 1f), 0.005f);
                case PropKind.AshBeamFallen: return new Entry(new Vector3(3.54f, 0.67f, 2.00f), 0.1f, false, true, s_fullBox, 0.008f);
                case PropKind.AshDriftSmall: return new Entry(new Vector3(1.26f, 0.20f, 1.00f), 0.2f, false, false, s_fullBox, 0.02f);
                case PropKind.AshDriftMedium: return new Entry(new Vector3(2.17f, 0.34f, 1.67f), 0.2f, false, false, s_fullBox, 0.015f);
                case PropKind.AshDriftLarge: return new Entry(new Vector3(3.54f, 0.52f, 2.59f), 0.2f, false, false, s_fullBox, 0.01f);
                case PropKind.AshEmberStrip: return new Entry(new Vector3(2.45f, 0.13f, 0.80f), 0.1f, false, false, s_fullBox, 0.015f);
                case PropKind.AshEmberPile: return new Entry(new Vector3(1.27f, 0.33f, 1.22f), 0.1f, false, false, s_fullBox, 0.015f);
                case PropKind.AshEmberFissure: return new Entry(new Vector3(1.79f, 0.15f, 1.15f), 0.1f, false, false, s_fullBox, 0.015f);
                case PropKind.AshBurntCart: return new Entry(new Vector3(3.16f, 1.20f, 1.66f), 0f, true, true, new Vector2(0.85f, 0.9f), 0.005f);
                case PropKind.AshBurntFurniture: return new Entry(new Vector3(2.39f, 0.88f, 1.65f), 0f, true, true, new Vector2(0.85f, 0.9f), 0.008f);
                case PropKind.AshScorchedStump: return new Entry(new Vector3(1.27f, 1.24f, 1.21f), 0.03f, true, true, new Vector2(0.6f, 1f), 0.01f);
                case PropKind.AshFallenTrunk: return new Entry(new Vector3(3.63f, 0.89f, 1.33f), 0.1f, false, true, s_fullBox, 0.008f);
                case PropKind.AshCultBrazier: return new Entry(new Vector3(0.98f, 0.99f, 0.98f), 0f, true, true, new Vector2(0.6f, 1f), 0.008f);
                case PropKind.AshGateFrame: return new Entry(new Vector3(3.37f, 2.62f, 1.56f), 0f, false, true, s_fullBox, 0.005f);

                // Blade Mury, sizes measured by Build Prop Set. The bone piles, flowers,
                // chalk drifts and cloth strips claim no box; the ossuary panel stands in
                // the wall face and the wall gives its collision; only the sarcophagi and
                // the stele are solid (sheet §5).
                case PropKind.BladeBonePileSmall: return new Entry(new Vector3(0.91f, 0.21f, 0.62f), 0.05f, false, false, s_fullBox, 0.02f);
                case PropKind.BladeBonePileMedium: return new Entry(new Vector3(1.45f, 0.24f, 1.31f), 0.05f, false, false, s_fullBox, 0.015f);
                case PropKind.BladeBonePileLarge: return new Entry(new Vector3(1.59f, 0.27f, 1.74f), 0.05f, false, false, s_fullBox, 0.01f);
                // The remade panels (muse27) are 0.42 m of frame plus a skull fallen
                // at the foot, so the depth below runs to that skull; placement sinks
                // only the back plate (ChamberDresser.PanelInWall).
                case PropKind.BladeOssuaryPanel: return new Entry(new Vector3(2.46f, 2.37f, 0.84f), 0f, false, true, s_fullBox, 0.005f);
                case PropKind.BladeOssuaryPanelB: return new Entry(new Vector3(2.47f, 2.37f, 0.83f), 0f, false, true, s_fullBox, 0.005f);
                case PropKind.BladeOssuaryPanelC: return new Entry(new Vector3(2.47f, 2.36f, 0.67f), 0f, false, true, s_fullBox, 0.005f);
                case PropKind.BladePaleFlowers: return new Entry(new Vector3(0.78f, 0.95f, 0.55f), 0f, false, false, s_fullBox, 0.02f);
                case PropKind.BladeSarcophagusClosed: return new Entry(new Vector3(2.35f, 1.14f, 1.10f), 0f, true, true, new Vector2(0.92f, 1f), 0.005f);
                case PropKind.BladeSarcophagusOpen: return new Entry(new Vector3(2.90f, 1.05f, 2.22f), 0f, true, true, new Vector2(0.92f, 1f), 0.005f);
                case PropKind.BladeShrineStele: return new Entry(new Vector3(1.15f, 2.02f, 0.55f), 0f, true, true, new Vector2(0.85f, 1f), 0.005f);
                case PropKind.BladeDustDrift: return new Entry(new Vector3(2.39f, 0.18f, 1.29f), 0.2f, false, false, s_fullBox, 0.015f);
                // The beam was modelled at 1.92 m with the hems at about 0.6 m; the built
                // bounds stand on the ground (1.33 m tall), so the dressing lifts it back.
                case PropKind.BladeClothStrips: return new Entry(new Vector3(1.50f, 1.33f, 0.29f), 0f, false, true, s_fullBox, 0.008f);

                // Glebia, sizes measured by Build Prop Set (docs/krainy/glebia.md §3).
                // The small shards and the black pools claim no box; the tall shard is
                // solid at its base, the spike cluster only at its middle spike, the
                // monolith and the arch in full; the floating cluster hangs over the
                // wall tops, out of the walk space, and has no collider at all. The
                // pool disc sinks until only its wet rim stands over the paving.
                // Second look (muse26): sizes of the fractured-obsidian rebuilds,
                // measured by Build Prop Set like the first set.
                case PropKind.GlebiaShardSmall: return new Entry(new Vector3(0.35f, 0.64f, 0.35f), 0.08f, false, false, s_fullBox, 0.02f);
                case PropKind.GlebiaShard: return new Entry(new Vector3(0.57f, 1.53f, 0.63f), 0.04f, true, true, new Vector2(0.6f, 1f), 0.01f);
                case PropKind.GlebiaSpikeCluster: return new Entry(new Vector3(1.90f, 2.96f, 1.24f), 0.02f, true, true, new Vector2(0.35f, 1f), 0.005f);
                case PropKind.GlebiaSpikeFan: return new Entry(new Vector3(1.92f, 3.07f, 1.79f), 0.02f, true, true, new Vector2(0.35f, 1f), 0.005f);
                case PropKind.GlebiaSpikeBroken: return new Entry(new Vector3(2.27f, 3.13f, 2.45f), 0.02f, true, true, new Vector2(0.35f, 1f), 0.005f);
                case PropKind.GlebiaMonolith: return new Entry(new Vector3(1.01f, 3.25f, 0.44f), 0f, true, true, new Vector2(0.92f, 1f), 0.004f);
                case PropKind.GlebiaMonolithLean: return new Entry(new Vector3(1.21f, 3.03f, 0.47f), 0f, true, true, new Vector2(0.92f, 1f), 0.004f);
                case PropKind.GlebiaMonolithSplit: return new Entry(new Vector3(1.05f, 3.18f, 0.45f), 0f, true, true, new Vector2(0.92f, 1f), 0.004f);
                case PropKind.GlebiaFloating: return new Entry(new Vector3(3.95f, 1.83f, 2.81f), 0f, false, true, s_fullBox, 0.003f);
                case PropKind.GlebiaArch: return new Entry(new Vector3(3.64f, 3.51f, 0.55f), 0f, true, true, s_fullBox, 0.004f);
                case PropKind.GlebiaPool: return new Entry(new Vector3(3.77f, 0.38f, 3.50f), 0.75f, false, false, s_fullBox, 0.006f);
                case PropKind.DeadOak: return new Entry(new Vector3(7.43f, 8.10f, 5.81f), 0f, true, true, s_fullBox, 0.003f);
                case PropKind.DeadOakSmall: return new Entry(new Vector3(5.54f, 6.68f, 4.79f), 0f, true, true, s_fullBox, 0.003f);
                case PropKind.DeadAsh: return new Entry(new Vector3(3.77f, 7.10f, 4.14f), 0f, true, true, s_fullBox, 0.003f);
                case PropKind.DeadAshTall: return new Entry(new Vector3(4.57f, 8.62f, 3.82f), 0f, true, true, s_fullBox, 0.003f);
                default: return new Entry(Vector3.one, 0f, true, true, s_fullBox, 0.005f);
            }
        }

        /// <summary>
        /// Where the flame of a burning prop sits, in the prop's own frame before scaling (the
        /// middle of its base at the origin); false for kinds that never burn. Fire pits burn on
        /// the ground; a brazier in its basket; a torch at its wrapped head; lamps behind their glass.
        /// </summary>
        public static bool TryGetFlameSocket(PropKind kind, out Vector3 socket)
        {
            switch (kind)
            {
                case PropKind.FirePit: socket = new Vector3(0f, 0.02f, 0f); return true;
                case PropKind.HunterWatch: socket = new Vector3(0f, 1.94f, 0f); return true;
                case PropKind.Brazier: socket = new Vector3(0f, 0.6f, 0f); return true;
                case PropKind.AshCultBrazier: socket = new Vector3(0f, 0.9f, 0f); return true;
                case PropKind.WallTorch: socket = new Vector3(0f, 0.49f, 0.11f); return true;
                case PropKind.OilLamp: socket = new Vector3(0f, 0.34f, 0f); return true;
                case PropKind.Lantern: socket = new Vector3(0f, 0.2f, 0f); return true;
                default: socket = Vector3.zero; return false;
            }
        }

        /// <summary>How far the model of a root piece reaches behind the wall face (its blocks and the roots' hidden starts), metres.</summary>
        public const float RootPieceInWall = 0.45f;

        /// <summary>True for the modelled breaches with roots (<see cref="PropKind.RootsNarrow"/> to <see cref="PropKind.RootsMass"/>).</summary>
        /// <summary>
        /// Where the middle of a root piece's bounds lies along the wall (model +X) from its
        /// origin, metres: the roots fan out unevenly, so the origin is not the middle.
        /// </summary>
        public static float RootPieceCentre(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.RootsNarrow: return 0.12f;
                case PropKind.RootsWide: return -0.23f;
                case PropKind.RootsLow: return -0.52f;
                case PropKind.RootsHigh: return 0.18f;
                default: return 0f;
            }
        }

        /// <summary>Height of the trunk capsule of a standing tree, metres before scaling; its middle is at half this height.</summary>
        public const float TrunkHeight = 3f;

        /// <summary>True for the modelled standing dead trees (<see cref="PropKind.DeadOak"/> to <see cref="PropKind.DeadAshTall"/>).</summary>
        public static bool IsStandingTree(PropKind kind)
        {
            return kind >= PropKind.DeadOak && kind <= PropKind.DeadAshTall;
        }

        /// <summary>Radius of a standing tree's trunk capsule in the model's frame, metres (Models/Props/Generated/dead_trees, measured by gpt3).</summary>
        public static float TrunkRadius(PropKind kind)
        {
            switch (kind)
            {
                case PropKind.DeadOak: return 1.04f;
                case PropKind.DeadOakSmall: return 0.81f;
                case PropKind.DeadAsh: return 0.32f;
                case PropKind.DeadAshTall: return 0.41f;
                default: return 0.5f;
            }
        }

        /// <summary>
        /// The crown of a standing tree seen from above, in the model's frame around its pivot
        /// (the trunk foot): x and z of the bounds' corners, metres before scaling.
        /// </summary>
        public static void GetCrown(PropKind kind, out Vector2 min, out Vector2 max)
        {
            switch (kind)
            {
                case PropKind.DeadOak: min = new Vector2(-3.54f, -3.15f); max = new Vector2(3.89f, 2.66f); return;
                case PropKind.DeadOakSmall: min = new Vector2(-2.62f, -2.60f); max = new Vector2(2.92f, 2.19f); return;
                case PropKind.DeadAsh: min = new Vector2(-1.38f, -2.48f); max = new Vector2(2.39f, 1.66f); return;
                case PropKind.DeadAshTall: min = new Vector2(-2.90f, -1.80f); max = new Vector2(1.67f, 2.02f); return;
                default: min = new Vector2(-0.5f, -0.5f); max = new Vector2(0.5f, 0.5f); return;
            }
        }

        public static bool IsRootPiece(PropKind kind)
        {
            return kind >= PropKind.RootsNarrow && kind <= PropKind.RootsMass;
        }

        /// <summary>True for the kinds that come from the scanned models of the prop set.</summary>
        public static bool IsModel(PropKind kind)
        {
            return kind < PropKind.RubbleBlock;
        }

        /// <summary>True for the fallen masonry merged per fragment: wall blocks and column drums.</summary>
        public static bool IsRubble(PropKind kind)
        {
            return kind == PropKind.RubbleBlock || kind == PropKind.RubbleDrum;
        }
    }
}
