using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor.World
{
    /// <summary>
    /// Builds what the chamber dressing needs: import settings of the prop models and their
    /// textures (1K at most), one Labyrinth/Prop material per scanned model, the bark and
    /// charred-log materials of the generated props, the fire and water materials, and the
    /// <see cref="PropSet"/> asset in Resources/World that references all of them together
    /// with the measured parts and bounds of every model and the fire and water sounds.
    /// <para>
    /// Safe to run again: it overwrites what it made before. As with the world materials, a
    /// material is rebuilt from the shader's defaults plus the values in
    /// <see cref="s_families"/>, so the look is tuned there and in the shaders, not in the
    /// Inspector.
    /// </para>
    /// </summary>
    public static class PropSetBuilder
    {
        public const string MenuPath = "Tools/Labyrinth/Build Prop Set";

        public const string ModelRoot = "Assets/_Project/Models";
        public const string PropFolder = ModelRoot + "/Props";
        public const string MaterialFolder = "Assets/_Project/Materials/Props";
        public const string AudioFolder = "Assets/_Project/Audio/Ambience";
        public const string PropShaderName = "Labyrinth/Prop";
        public const string FireShaderName = "Labyrinth/Fire";
        public const string WaterShaderName = "Labyrinth/Water";
        public const string SettingsPath = WorldMaterialBuilder.SettingsFolder + "/" + PropSet.ResourceName + ".asset";

        /// <summary>The modelled fallen masonry (Tools/blender/props/rubble.py): LOD0 and LOD1 of every piece.</summary>
        public const string RubbleFbx = PropFolder + "/rubble/rubble_pieces.fbx";

        public const string RubbleMaterialPath = MaterialFolder + "/M_Prop_Rubble.mat";

        private static readonly Regex s_rubbleName = new Regex(@"^rubble_(\w+?)_LOD(\d)$", RegexOptions.Compiled);

        /// <summary>Props are seen from a few metres at most; 1K keeps their texture memory small.</summary>
        public const int TextureSize = 1024;

        private static readonly Regex s_lodSuffix = new Regex(@"_LOD(\d+)$", RegexOptions.Compiled);

        private enum Family
        {
            Stone,
            Wood,
            Bark,
            Metal,
            Glass,
            Charred,
            Iron,
            Bone,
            Cloth,

            // The dark gap a root breach opens in the wall and the black earth it pushes up.
            Gap,

            // Old roots bared by the wind: paler and greyer than the bark of the trunks.
            RootBark,
        }

        private sealed class Source
        {
            public PropKind Kind;
            public string Folder;
            public Family Family;
            public int FirstLod;

            /// <summary>The FBX in the folder when it holds more than one.</summary>
            public string File;

            /// <summary>
            /// Models scripted in Blender name their materials after the texture sets of
            /// <see cref="s_textureSets"/> and may use several; the scans have one body material.
            /// </summary>
            public bool TextureSets;

            /// <summary>
            /// The model keeps the origin it was made with instead of standing centred on it:
            /// the root pieces have theirs at the wall foot, with part of the model behind it.
            /// </summary>
            public bool KeepOrigin;

            /// <summary>
            /// The model brings its own materials, made by another builder (the dead trees:
            /// Editor/Props/DeadTreeModelBuilder); they are used as the FBX has them.
            /// </summary>
            public bool OwnMaterials;
        }

        // The texture sets of the models scripted in Blender (Tools/blender/props/proplib.py,
        // SETS): material name in the FBX -> folder that holds the textures, texture prefix, look.
        private static readonly Dictionary<string, (string folder, string prefix, Family family)> s_textureSets =
            new Dictionary<string, (string, string, Family)>(StringComparer.Ordinal)
            {
                ["rusty_iron"] = (PropFolder + "/iron_gibbet_cage", "rusty_iron", Family.Iron),
                ["wet_wood"] = (PropFolder + "/wall_torch", "wet_wood", Family.Wood),
                ["bone"] = (PropFolder + "/bones", "bone", Family.Bone),
                ["dirty_cloth"] = (PropFolder + "/bedroll", "dirty_cloth", Family.Cloth),

                // The burnt, wrapped head of the wall torch: the rag half of the wood set, charred.
                ["torch_head"] = (PropFolder + "/wall_torch", "wet_wood", Family.Charred),

                // The roots bursting the walls (Tools/blender/props/wall_roots.py); their
                // masonry is drawn with the rubble material (RubbleMaterialName).
                ["bark_willow_02"] = (PropFolder + "/wall_roots", "bark_willow_02", Family.RootBark),
                ["root_gap"] = (PropFolder + "/wall_roots", "bark_willow_02", Family.Gap),
            };

        /// <summary>A material of this name in a scripted model is drawn with the merged rubble's material (world-projected rock, data in the vertex colour).</summary>
        private const string RubbleMaterialName = "rubble";

        // Kind -> folder with one FBX and a textures/ folder, and how its surface behaves.
        private static readonly Source[] s_sources =
        {
            new Source { Kind = PropKind.Boulder, Folder = PropFolder + "/boulder_01", Family = Family.Stone },
            new Source { Kind = PropKind.BoulderLong, Folder = PropFolder + "/namaqualand_boulder_02", Family = Family.Stone },
            new Source { Kind = PropKind.BoulderFlat, Folder = PropFolder + "/namaqualand_boulder_05", Family = Family.Stone },
            new Source { Kind = PropKind.BoulderSmall, Folder = PropFolder + "/namaqualand_boulder_06", Family = Family.Stone },
            // Head-sized rocks and pebbles: the scans' finest levels are wasted on them.
            new Source { Kind = PropKind.Rock, Folder = PropFolder + "/rock_07", Family = Family.Stone, FirstLod = 2 },
            new Source { Kind = PropKind.Stone, Folder = PropFolder + "/stone_01", Family = Family.Stone, FirstLod = 1 },
            new Source { Kind = PropKind.StoneRow, Folder = PropFolder + "/namaqualand_stones_01", Family = Family.Stone },
            new Source { Kind = PropKind.FirePit, Folder = PropFolder + "/stone_fire_pit", Family = Family.Stone },
            new Source { Kind = PropKind.Crate, Folder = PropFolder + "/wooden_crate_01", Family = Family.Wood },
            new Source { Kind = PropKind.CrateLarge, Folder = PropFolder + "/wooden_crate_02", Family = Family.Wood },
            new Source { Kind = PropKind.Bucket, Folder = PropFolder + "/wooden_bucket_01", Family = Family.Wood },
            new Source { Kind = PropKind.OilLamp, Folder = PropFolder + "/vintage_oil_lamp", Family = Family.Metal },
            new Source { Kind = PropKind.Lantern, Folder = PropFolder + "/wooden_lantern_01", Family = Family.Wood },
            new Source { Kind = PropKind.DeadTrunk, Folder = PropFolder + "/dead_quiver_trunk", Family = Family.Bark },
            new Source { Kind = PropKind.Stump, Folder = PropFolder + "/tree_stump_01", Family = Family.Bark },
            new Source { Kind = PropKind.StumpWide, Folder = PropFolder + "/tree_stump_02", Family = Family.Bark },
            new Source { Kind = PropKind.Branches, Folder = PropFolder + "/dry_branches_medium_01", Family = Family.Bark },
            new Source { Kind = PropKind.Ladder, Folder = PropFolder + "/wooden_ladder", Family = Family.Wood },

            // The most detailed level has 83 thousand triangles; the next one is plenty.
            new Source { Kind = PropKind.FallenTrunk, Folder = ModelRoot + "/dead_tree_trunk_02", Family = Family.Bark, FirstLod = 1 },

            // Scripted in Blender, one level of detail each.
            new Source { Kind = PropKind.Cage, Folder = PropFolder + "/iron_gibbet_cage", File = "iron_gibbet_cage.fbx", TextureSets = true },
            new Source { Kind = PropKind.CageFallen, Folder = PropFolder + "/iron_gibbet_cage", File = "iron_gibbet_cage_fallen.fbx", TextureSets = true },
            new Source { Kind = PropKind.Brazier, Folder = PropFolder + "/iron_brazier", TextureSets = true },
            new Source { Kind = PropKind.WallTorch, Folder = PropFolder + "/wall_torch", TextureSets = true },
            new Source { Kind = PropKind.Chain, Folder = PropFolder + "/iron_chain", File = "iron_chain_1m.fbx", TextureSets = true },
            new Source { Kind = PropKind.ChainManacle, Folder = PropFolder + "/iron_chain", File = "iron_chain_manacle.fbx", TextureSets = true },
            new Source { Kind = PropKind.Bedroll, Folder = PropFolder + "/bedroll", File = "bedroll_flat.fbx", TextureSets = true },
            new Source { Kind = PropKind.BedrollRolled, Folder = PropFolder + "/bedroll", File = "bedroll_rolled.fbx", TextureSets = true },
            new Source { Kind = PropKind.Femur, Folder = PropFolder + "/bones", File = "bone_femur.fbx", TextureSets = true },
            new Source { Kind = PropKind.Rib, Folder = PropFolder + "/bones", File = "bone_rib.fbx", TextureSets = true },
            new Source { Kind = PropKind.BonesPile, Folder = PropFolder + "/bones", File = "bones_pile.fbx", TextureSets = true },
            new Source { Kind = PropKind.Skull, Folder = PropFolder + "/skull", TextureSets = true },

            // Package H: image to model (TRELLIS.2), cleaned in Blender, one mesh each.
            new Source { Kind = PropKind.Well, Folder = PropFolder + "/Generated/stone_well", Family = Family.Stone },
            new Source { Kind = PropKind.Statue, Folder = PropFolder + "/Generated/veiled_statue", Family = Family.Stone },

            // Camp goods, one level of detail each.
            new Source { Kind = PropKind.Barrel, Folder = PropFolder + "/wine_barrel_01", Family = Family.Wood },
            new Source { Kind = PropKind.CookingPot, Folder = PropFolder + "/brass_pot_02", Family = Family.Metal },
            new Source { Kind = PropKind.Axe, Folder = PropFolder + "/wooden_axe_02", Family = Family.Wood },

            // The Dead Forest: scans reduced in Blender (Tools/blender/props/decimate_scan.py).
            new Source { Kind = PropKind.RootMass, Folder = PropFolder + "/root_cluster_01", Family = Family.Bark },
            new Source { Kind = PropKind.ThinLog, Folder = PropFolder + "/dead_tree_trunk", Family = Family.Bark },

            // Roots bursting the walls: modelled in Blender, three levels of detail each.
            new Source { Kind = PropKind.RootsNarrow, Folder = PropFolder + "/wall_roots", File = "roots_narrow.fbx", TextureSets = true, KeepOrigin = true },
            new Source { Kind = PropKind.RootsWide, Folder = PropFolder + "/wall_roots", File = "roots_wide.fbx", TextureSets = true, KeepOrigin = true },
            new Source { Kind = PropKind.RootsLow, Folder = PropFolder + "/wall_roots", File = "roots_low.fbx", TextureSets = true, KeepOrigin = true },
            new Source { Kind = PropKind.RootsHigh, Folder = PropFolder + "/wall_roots", File = "roots_high.fbx", TextureSets = true, KeepOrigin = true },
            new Source { Kind = PropKind.RootsMass, Folder = PropFolder + "/wall_roots", File = "roots_mass.fbx", TextureSets = true, KeepOrigin = true },

            // Standing dead trees: image to model (gpt3), three levels of detail each, pivot at
            // the trunk foot, materials from Tools/Labyrinth/Build Dead Tree Models.
            new Source { Kind = PropKind.HunterScaffold, Folder = PropFolder + "/HunterQuarter", File = "Scaffold.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.HunterLowScaffold, Folder = PropFolder + "/HunterQuarter", File = "LowScaffold.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.HunterWalk, Folder = PropFolder + "/HunterQuarter", File = "Walk.fbx", KeepOrigin = true, OwnMaterials = true },
            new Source { Kind = PropKind.HunterBend, Folder = PropFolder + "/HunterQuarter", File = "Bend.fbx", KeepOrigin = true, OwnMaterials = true },
            new Source { Kind = PropKind.HunterBreak, Folder = PropFolder + "/HunterQuarter", File = "Break.fbx", KeepOrigin = true, OwnMaterials = true },
            new Source { Kind = PropKind.HunterStandard, Folder = PropFolder + "/HunterQuarter", File = "Standard.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.HunterDrape, Folder = PropFolder + "/HunterQuarter", File = "Drape.fbx", KeepOrigin = true, OwnMaterials = true },
            new Source { Kind = PropKind.HunterStakes, Folder = PropFolder + "/HunterQuarter", File = "Stakes.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.HunterTrophies, Folder = PropFolder + "/HunterQuarter", File = "Trophies.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.HunterWatch, Folder = PropFolder + "/HunterQuarter", File = "Watch.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.HunterStores, Folder = PropFolder + "/HunterQuarter", File = "Stores.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshBeamLean, Folder = PropFolder + "/Popielisko", File = "BeamLean.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshBeamFallen, Folder = PropFolder + "/Popielisko", File = "BeamFallen.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshDriftSmall, Folder = PropFolder + "/Popielisko", File = "AshDriftSmall.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshDriftMedium, Folder = PropFolder + "/Popielisko", File = "AshDriftMedium.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshDriftLarge, Folder = PropFolder + "/Popielisko", File = "AshDriftLarge.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshEmberStrip, Folder = PropFolder + "/Popielisko", File = "EmberStrip.fbx", KeepOrigin = false, OwnMaterials = true },
new Source { Kind = PropKind.AshEmberPile, Folder = PropFolder + "/Popielisko", File = "EmberPile.fbx", KeepOrigin = false, OwnMaterials = true },
new Source { Kind = PropKind.AshEmberFissure, Folder = PropFolder + "/Popielisko", File = "EmberFissure.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshBurntCart, Folder = PropFolder + "/Popielisko", File = "BurntCart.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshBurntFurniture, Folder = PropFolder + "/Popielisko", File = "BurntFurniture.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshScorchedStump, Folder = PropFolder + "/Popielisko", File = "ScorchedStump.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshFallenTrunk, Folder = PropFolder + "/Popielisko", File = "FallenTrunkScorched.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshCultBrazier, Folder = PropFolder + "/Popielisko", File = "CultBrazier.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.AshGateFrame, Folder = PropFolder + "/Popielisko", File = "GateFrameBurnt.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeBonePileSmall, Folder = PropFolder + "/BladeMury", File = "BonePileSmall.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeBonePileMedium, Folder = PropFolder + "/BladeMury", File = "BonePileMedium.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeBonePileLarge, Folder = PropFolder + "/BladeMury", File = "BonePileLarge.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeOssuaryPanel, Folder = PropFolder + "/BladeMury", File = "OssuaryPanel.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeOssuaryPanelB, Folder = PropFolder + "/BladeMury", File = "OssuaryPanelB.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeOssuaryPanelC, Folder = PropFolder + "/BladeMury", File = "OssuaryPanelC.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladePaleFlowers, Folder = PropFolder + "/BladeMury", File = "PaleFlowers.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeSarcophagusClosed, Folder = PropFolder + "/BladeMury", File = "SarcophagusClosed.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeSarcophagusOpen, Folder = PropFolder + "/BladeMury", File = "SarcophagusOpen.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeShrineStele, Folder = PropFolder + "/BladeMury", File = "ShrineStele.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeDustDrift, Folder = PropFolder + "/BladeMury", File = "DustDrift.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.BladeClothStrips, Folder = PropFolder + "/BladeMury", File = "ClothStrips.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaShardSmall, Folder = PropFolder + "/Glebia", File = "ShardSmall.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaShard, Folder = PropFolder + "/Glebia", File = "Shard.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaSpikeCluster, Folder = PropFolder + "/Glebia", File = "SpikeCluster.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaSpikeFan, Folder = PropFolder + "/Glebia", File = "SpikeFan.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaSpikeBroken, Folder = PropFolder + "/Glebia", File = "SpikeBroken.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaMonolith, Folder = PropFolder + "/Glebia", File = "Monolith.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaMonolithLean, Folder = PropFolder + "/Glebia", File = "MonolithLean.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaMonolithSplit, Folder = PropFolder + "/Glebia", File = "MonolithSplit.fbx", KeepOrigin = false, OwnMaterials = true },
            // The floating cluster keeps its modelled origin: the pivot sits in the
            // middle of the fragments, and the dressing hangs it over the wall tops.
            new Source { Kind = PropKind.GlebiaFloating, Folder = PropFolder + "/Glebia", File = "FloatingCluster.fbx", KeepOrigin = true, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaArch, Folder = PropFolder + "/Glebia", File = "CrackedArch.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.GlebiaPool, Folder = PropFolder + "/Glebia", File = "BlackPool.fbx", KeepOrigin = false, OwnMaterials = true },
            new Source { Kind = PropKind.DeadOak, Folder = PropFolder + "/Generated/dead_trees", File = "dead_oak.fbx", KeepOrigin = true, OwnMaterials = true },
            new Source { Kind = PropKind.DeadOakSmall, Folder = PropFolder + "/Generated/dead_trees", File = "dead_oak_b.fbx", KeepOrigin = true, OwnMaterials = true },
            new Source { Kind = PropKind.DeadAsh, Folder = PropFolder + "/Generated/dead_trees", File = "dead_ash.fbx", KeepOrigin = true, OwnMaterials = true },
            new Source { Kind = PropKind.DeadAshTall, Folder = PropFolder + "/Generated/dead_trees", File = "dead_ash_b.fbx", KeepOrigin = true, OwnMaterials = true },
        };

        // The look of each family: graded to the walls' cold palette, wood and bark a little warmer.
        private static readonly Dictionary<Family, (string property, object value)[]> s_families = new Dictionary<Family, (string, object)[]>
        {
            [Family.Stone] = new (string, object)[]
            {
                ("_Tint", new Color(0.43f, 0.44f, 0.43f)), ("_Saturation", 0.3f), ("_MossAmount", 0.9f), ("_Porosity", 1f),
                ("_Smoothness", 0.8f), ("_WetDarkening", 0.55f), ("_WetSmoothness", 0.62f),
            },
            [Family.Wood] = new (string, object)[]
            {
                ("_Tint", new Color(0.27f, 0.245f, 0.215f)), ("_Saturation", 0.42f), ("_MossAmount", 0.35f), ("_Porosity", 0.9f),
                ("_Smoothness", 0.7f), ("_WetDarkening", 0.6f), ("_WetSmoothness", 0.45f),
            },
            [Family.Bark] = new (string, object)[]
            {
                ("_Tint", new Color(0.31f, 0.295f, 0.27f)), ("_Saturation", 0.32f), ("_MossAmount", 0.6f), ("_Porosity", 0.9f),
                ("_Smoothness", 0.6f), ("_WetDarkening", 0.6f), ("_WetSmoothness", 0.42f),
            },
            [Family.Metal] = new (string, object)[]
            {
                ("_Tint", new Color(0.30f, 0.27f, 0.22f)), ("_Saturation", 0.45f), ("_MossAmount", 0f), ("_Porosity", 0.35f),
                ("_Smoothness", 0.9f), ("_Metallic", 1f), ("_WetSmoothness", 0.7f),
            },
            [Family.Glass] = new (string, object)[]
            {
                ("_Tint", new Color(0.10f, 0.11f, 0.10f)), ("_Saturation", 0.3f), ("_MossAmount", 0f), ("_Porosity", 0.1f),
                ("_Smoothness", 1f), ("_NormalStrength", 0.3f), ("_Variation", 0f),
                ("_GlowColor", new Color(1.9f, 0.85f, 0.34f)), ("_GlowPattern", 0f),
            },
            [Family.Charred] = new (string, object)[]
            {
                ("_Tint", new Color(0.035f, 0.032f, 0.03f)), ("_Saturation", 0.15f), ("_MossAmount", 0f), ("_Porosity", 0.5f),
                ("_Smoothness", 0.35f), ("_Variation", 0.25f),

                // Embers in the logs of a burning fire and in the head of a lit torch.
                ("_GlowColor", new Color(2.4f, 0.62f, 0.12f)), ("_GlowPattern", 1f),
            },

            // Rust over forged iron, varied in patches; bare metal on rounded bars and edges (_Wear).
            [Family.Iron] = new (string, object)[]
            {
                ("_Tint", new Color(0.29f, 0.205f, 0.15f)), ("_Saturation", 0.62f), ("_MossAmount", 0.08f), ("_Porosity", 0.45f),
                ("_Smoothness", 0.7f), ("_Metallic", 1f), ("_WetDarkening", 0.7f), ("_WetSmoothness", 0.6f), ("_Variation", 0.15f),
                ("_Wear", 1f),
            },

            // Old bone: pale, dull, a little yellow, stained where it lay.
            [Family.Bone] = new (string, object)[]
            {
                ("_Tint", new Color(0.62f, 0.595f, 0.53f)), ("_Saturation", 0.38f), ("_MossAmount", 0.12f), ("_Porosity", 0.8f),
                ("_Smoothness", 0.6f), ("_WetDarkening", 0.7f), ("_WetSmoothness", 0.45f), ("_Variation", 0.15f),
            },

            // Dirty undyed wool and leather: grey-brown, a little darker than the paving, matt,
            // soaks up the rain without turning black.
            [Family.Cloth] = new (string, object)[]
            {
                ("_Tint", new Color(0.38f, 0.355f, 0.315f)), ("_Saturation", 0.4f), ("_MossAmount", 0.1f), ("_Porosity", 1f),
                ("_Smoothness", 0.45f), ("_WetDarkening", 0.68f), ("_WetSmoothness", 0.3f), ("_Variation", 0.15f),
            },

            [Family.RootBark] = new (string, object)[]
            {
                ("_Tint", new Color(0.47f, 0.44f, 0.40f)), ("_Saturation", 0.38f), ("_MossAmount", 0.45f), ("_Porosity", 0.9f),
                ("_Smoothness", 0.55f), ("_WetDarkening", 0.6f), ("_WetSmoothness", 0.42f), ("_Variation", 0.12f),
            },

            // A hole into the dark core of the wall, crumbled earth and rotten wood: almost
            // black, a little brown, dull.
            [Family.Gap] = new (string, object)[]
            {
                ("_Tint", new Color(0.045f, 0.038f, 0.032f)), ("_Saturation", 0.35f), ("_MossAmount", 0f), ("_Porosity", 0.6f),
                ("_Smoothness", 0.3f), ("_WetDarkening", 0.4f), ("_WetSmoothness", 0.35f), ("_Variation", 0.2f),
            },
        };

        [MenuItem(MenuPath, priority = 22)]
        public static void BuildFromMenu()
        {
            Debug.Log(Build());
        }

        /// <summary>Builds or refreshes the prop set and returns a short report.</summary>
        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "[Labyrinth] Stop Play Mode before building the prop set.";
            }

            Shader propShader = Shader.Find(PropShaderName);
            Shader fireShader = Shader.Find(FireShaderName);
            Shader waterShader = Shader.Find(WaterShaderName);
            if (propShader == null || fireShader == null || waterShader == null)
            {
                return $"[Labyrinth] Shaders '{PropShaderName}', '{FireShaderName}' and '{WaterShaderName}' are needed; nothing built.";
            }

            WorldMaterialBuilder.EnsureFolder(MaterialFolder);
            WorldMaterialBuilder.EnsureFolder(WorldMaterialBuilder.SettingsFolder);

            var report = new StringBuilder("[Labyrinth] Prop set built.\n");
            int reimported = 0;
            var models = new List<PropModel>(s_sources.Length);
            int totalTriangles = 0;

            // The rubble's material first: the root pieces draw their masonry with it.
            Material rubble = BuildRubbleMaterial(propShader);
            var setMaterials = new Dictionary<string, Material>(StringComparer.Ordinal) { [RubbleMaterialName] = rubble };
            foreach (Source source in s_sources)
            {
                string fbx = source.File != null ? source.Folder + "/" + source.File : FindSingle(source.Folder, "*.fbx");
                reimported += ApplyModelImport(fbx) ? 1 : 0;
                if (!source.OwnMaterials)
                {
                    reimported += ApplyTextureImport(source.Folder + "/textures");
                }

                Material body = null;
                Material glass = null;
                if (!source.TextureSets && !source.OwnMaterials)
                {
                    string baseName = Regex.Replace(Path.GetFileNameWithoutExtension(fbx), @"_\dk$", string.Empty);
                    string materialName = source.Kind == PropKind.Well ? "M_Prop_Well" : null;
                    body = BuildMaterial(propShader, source.Folder, baseName, string.Empty, source.Family, materialName);
                    glass = HasTextures(source.Folder, baseName, "_glass")
                        ? BuildMaterial(propShader, source.Folder, baseName, "_glass", Family.Glass)
                        : null;
                }

                PropModel model = BuildModel(source, fbx, body, glass, name => SetMaterial(propShader, name, setMaterials, ref reimported));
                models.Add(model);
                totalTriangles += model.Triangles;

                Bounds b = model.Bounds;
                report.Append(string.Format(CultureInfo.InvariantCulture,
                    "  {0}: {1} parts, {2} triangles, size {3:F2} x {4:F2} x {5:F2} m{6}\n",
                    source.Kind, model.Parts.Length, model.Triangles, b.size.x, b.size.y, b.size.z,
                    (glass != null ? ", with glass" : string.Empty)
                    + (source.KeepOrigin ? string.Format(CultureInfo.InvariantCulture, ", from {0:F2} {1:F2} {2:F2}", b.min.x, b.min.y, b.min.z) : string.Empty)));
            }

            // Fallen masonry: modelled pieces, merged at run time and drawn with the walls' rock.
            reimported += ApplyModelImport(RubbleFbx, true) ? 1 : 0;
            RubblePiece[] rubblePieces = BuildRubblePieces(RubbleFbx);
            foreach (RubblePiece piece in rubblePieces)
            {
                report.Append(string.Format(CultureInfo.InvariantCulture, "  rubble {0} ({1}): {2} / {3} triangles, size {4:F2} x {5:F2} x {6:F2} m\n",
                    piece.Name, piece.Shape, piece.Detailed.triangles.Length / 3, piece.Coarse.triangles.Length / 3,
                    piece.Bounds.size.x, piece.Bounds.size.y, piece.Bounds.size.z));
            }

            // The generated props reuse the fallen trunk's bark scan.
            const string barkFolder = ModelRoot + "/dead_tree_trunk_02";
            Material bark = BuildMaterial(propShader, barkFolder, "dead_tree_trunk_02", string.Empty, Family.Bark, "M_Prop_DeadTreeBark");
            Material charred = BuildMaterial(propShader, barkFolder, "dead_tree_trunk_02", string.Empty, Family.Charred, "M_Prop_Charred");

            Material flame = BuildEffectMaterial(fireShader, "M_Fire_Flame", ("_Mode", 0f));
            Material ember = BuildEffectMaterial(fireShader, "M_Fire_Ember", ("_Mode", 1f), ("_Intensity", 1.6f));
            Material water = BuildEffectMaterial(waterShader, "M_Water");

            // Down a well the water is dark and the bottom never shows.
            Material wellWater = BuildEffectMaterial(waterShader, "M_Water_Well", ("_Absorption", 20f), ("_ReflectionStrength", 0.45f),
                ("_SkyOcclusionFloor", 0.15f), ("_SpecularStrength", 1.5f));

            var fireLoops = new List<AudioClip>(3);
            foreach (string name in new[] { "fire_crackle_loop_01", "fire_crackle_loop_02", "fire_crackle_loop_03" })
            {
                AudioClip clip = LoadClip(name);
                if (clip != null)
                {
                    fireLoops.Add(clip);
                }
            }

            AudioClip waterLoop = LoadClip("water_drip_stone_loop_01");

            PropSet set = AssetDatabase.LoadAssetAtPath<PropSet>(SettingsPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<PropSet>();
                AssetDatabase.CreateAsset(set, SettingsPath);
            }

            set.SetModels(models.ToArray());
            set.BarkMaterial = bark;
            set.RubblePieces = rubblePieces;
            set.RubbleMaterial = rubble;
            set.CharredMaterial = charred;
            set.FlameMaterial = flame;
            set.EmberMaterial = ember;
            set.WaterMaterial = water;
            set.WellWaterMaterial = wellWater;
            set.FireLoops = fireLoops.ToArray();
            set.WaterLoop = waterLoop;
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();

            report.Append(string.Format(CultureInfo.InvariantCulture,
                "{0} models, {1} triangles at full detail in all; {2} imports changed; {3} fire loops, water loop {4}.\nSettings: {5} (complete: {6}).",
                models.Count, totalTriangles, reimported, fireLoops.Count, waterLoop != null ? "found" : "missing", SettingsPath, set.IsComplete));
            return report.ToString();
        }

        // ---- Models ----

        // The material of a texture set, made once per build.
        private static Material SetMaterial(Shader shader, string sourceName, Dictionary<string, Material> made, ref int reimported)
        {
            if (sourceName.StartsWith(RubbleMaterialName, StringComparison.Ordinal))
            {
                return made[RubbleMaterialName];
            }

            string key = null;
            foreach (string name in s_textureSets.Keys)
            {
                // Blender may add ".001" and the importer the file name; the longest match wins.
                if (sourceName.StartsWith(name, StringComparison.Ordinal) && (key == null || name.Length > key.Length))
                {
                    key = name;
                }
            }

            if (key == null)
            {
                throw new InvalidDataException($"Material '{sourceName}' is not one of the texture sets of the scripted props.");
            }

            if (!made.TryGetValue(key, out Material material))
            {
                (string folder, string prefix, Family family) = s_textureSets[key];
                reimported += ApplyTextureImport(folder + "/textures");
                material = BuildMaterial(shader, folder, prefix, string.Empty, family, "M_Prop_" + key);
                made.Add(key, material);
            }

            return material;
        }

        private static PropModel BuildModel(Source source, string fbx, Material body, Material glass, Func<string, Material> setMaterial)
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (root == null)
            {
                throw new FileNotFoundException($"Model not found: {fbx}");
            }

            // Parts by name; the levels of detail of one part share the name up to "_LODn".
            var groups = new SortedDictionary<string, SortedDictionary<int, MeshFilter>>(StringComparer.Ordinal);
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || filter.name.IndexOf("flame", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                Match match = s_lodSuffix.Match(filter.name);
                string key = match.Success ? filter.name.Substring(0, match.Index) : filter.name;
                int lod = match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
                if (lod < source.FirstLod && match.Success)
                {
                    continue;
                }

                if (!groups.TryGetValue(key, out SortedDictionary<int, MeshFilter> levels))
                {
                    levels = new SortedDictionary<int, MeshFilter>();
                    groups.Add(key, levels);
                }

                levels[lod] = filter;
            }

            // Every part in the model's space as the file places it (the files carry a 100x
            // scale and a -90 degree turn about X on their nodes), then the whole model moved
            // so that it stands centred on the origin.
            var raw = new List<(Mesh[] lods, Material[] materials, Matrix4x4 matrix)>();
            var bounds = new Bounds();
            bool first = true;
            int triangles = 0;

            foreach (KeyValuePair<string, SortedDictionary<int, MeshFilter>> group in groups)
            {
                var lods = new List<Mesh>(group.Value.Count);
                MeshFilter detailed = null;
                foreach (KeyValuePair<int, MeshFilter> level in group.Value)
                {
                    lods.Add(level.Value.sharedMesh);
                    if (detailed == null)
                    {
                        detailed = level.Value;
                    }
                }

                Matrix4x4 matrix = detailed.transform.localToWorldMatrix;
                Mesh mesh = detailed.sharedMesh;
                var renderer = detailed.GetComponent<MeshRenderer>();
                var materials = new Material[mesh.subMeshCount];
                for (int s = 0; s < materials.Length; s++)
                {
                    string sourceName = renderer != null && s < renderer.sharedMaterials.Length && renderer.sharedMaterials[s] != null
                        ? renderer.sharedMaterials[s].name
                        : detailed.name;
                    if (source.OwnMaterials)
                    {
                        materials[s] = renderer != null && s < renderer.sharedMaterials.Length ? renderer.sharedMaterials[s] : null;
                        if (materials[s] == null)
                        {
                            throw new InvalidDataException($"{fbx} has no material in slot {s}; run {LabyrinthOfEndless.Editor.Props.DeadTreeModelBuilder.MenuPath} first.");
                        }

                        continue;
                    }

                    if (source.TextureSets)
                    {
                        materials[s] = setMaterial(sourceName);
                        continue;
                    }

                    bool isGlass = sourceName.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0
                        || (mesh.subMeshCount == 1 && detailed.name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0);
                    materials[s] = isGlass && glass != null ? glass : body;
                }

                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    triangles += (int)(mesh.GetIndexCount(s) / 3);
                }

                Bounds local = mesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = local.center + Vector3.Scale(local.extents,
                        new Vector3((c & 1) == 0 ? -1f : 1f, (c & 2) == 0 ? -1f : 1f, (c & 4) == 0 ? -1f : 1f));
                    Vector3 point = matrix.MultiplyPoint3x4(corner);
                    if (first)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(point);
                    }
                }

                raw.Add((lods.ToArray(), materials, matrix));
            }

            Vector3 offset = source.KeepOrigin ? Vector3.zero : new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
            var parts = new PropPart[raw.Count];
            for (int i = 0; i < raw.Count; i++)
            {
                Matrix4x4 matrix = raw[i].matrix;
                parts[i] = new PropPart(raw[i].lods, raw[i].materials, matrix.GetPosition() + offset, matrix.rotation, matrix.lossyScale);
            }

            bounds.center += offset;
            return new PropModel(source.Kind, parts, bounds, triangles);
        }

        private static bool ApplyModelImport(string fbx, bool readable = false)
        {
            if (!(AssetImporter.GetAtPath(fbx) is ModelImporter importer))
            {
                return false;
            }

            string before = EditorJsonUtility.ToJson(importer);
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.isReadable = readable;
            importer.generateSecondaryUV = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;

            // The merged rubble is lit with normals projected from the world; it needs no tangents.
            importer.importTangents = readable ? ModelImporterTangents.None : ModelImporterTangents.CalculateMikk;
            if (EditorJsonUtility.ToJson(importer) == before)
            {
                return false;
            }

            importer.SaveAndReimport();
            return true;
        }

        // ---- Rubble ----

        // Every rubble_<name>_LOD0/1 pair of the file, with the transform the file puts on its
        // node and the bounds of the detailed level after it.
        private static RubblePiece[] BuildRubblePieces(string fbx)
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (root == null)
            {
                throw new FileNotFoundException($"Rubble model not found: {fbx}. Run Tools/blender/props/rubble.py.");
            }

            var levels = new SortedDictionary<string, MeshFilter[]>(StringComparer.Ordinal);
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Match match = s_rubbleName.Match(filter.name);
                if (!match.Success || filter.sharedMesh == null)
                {
                    continue;
                }

                int lod = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                if (lod > 1)
                {
                    continue;
                }

                string name = match.Groups[1].Value;
                if (!levels.TryGetValue(name, out MeshFilter[] pair))
                {
                    pair = new MeshFilter[2];
                    levels.Add(name, pair);
                }

                pair[lod] = filter;
            }

            var pieces = new List<RubblePiece>(levels.Count);
            foreach (KeyValuePair<string, MeshFilter[]> level in levels)
            {
                MeshFilter detailed = level.Value[0];
                MeshFilter coarse = level.Value[1];
                if (detailed == null || coarse == null)
                {
                    throw new InvalidDataException($"Rubble piece '{level.Key}' needs both LOD0 and LOD1 in {fbx}.");
                }

                Matrix4x4 matrix = root.transform.worldToLocalMatrix * detailed.transform.localToWorldMatrix;
                Vector3[] vertices = detailed.sharedMesh.vertices;
                var bounds = new Bounds(matrix.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                foreach (Vector3 vertex in vertices)
                {
                    bounds.Encapsulate(matrix.MultiplyPoint3x4(vertex));
                }

                RubbleShape shape = level.Key.Contains("drum") ? RubbleShape.Drum
                    : level.Key.Contains("chip") ? RubbleShape.Chip : RubbleShape.Block;
                pieces.Add(new RubblePiece(level.Key, shape, detailed.sharedMesh, coarse.sharedMesh, matrix, bounds));
            }

            if (pieces.Count == 0)
            {
                throw new InvalidDataException($"No rubble_<name>_LOD0 meshes in {fbx}.");
            }

            return pieces.ToArray();
        }

        // The rubble wears the walls' second stone (the Rock064 scan) and their moss, graded
        // like the walls, so a block reads as fallen from the wall beside it.
        private static Material BuildRubbleMaterial(Shader shader)
        {
            MazeVisualSettings visuals = AssetDatabase.LoadAssetAtPath<MazeVisualSettings>(WorldMaterialBuilder.SettingsPath);
            Material wall = visuals != null ? visuals.WallMaterial : null;
            if (wall == null || wall.GetTexture("_StoneBAlbedo") == null)
            {
                throw new FileNotFoundException("The wall material is needed for the rubble; run Tools/Labyrinth/Build World Materials first.");
            }

            Material material = WorldMaterialBuilder.LoadOrCreateMaterial(RubbleMaterialPath, shader);
            WorldMaterialBuilder.ResetToShaderDefaults(material);
            material.SetTexture("_BaseMap", wall.GetTexture("_StoneBAlbedo"));
            material.SetTexture("_NormalMap", wall.GetTexture("_StoneBNormal"));
            material.SetTexture("_MaskMap", wall.GetTexture("_StoneBMask"));
            material.SetTexture("_MossMap", wall.GetTexture("_MossAlbedo"));
            Vector4 calibration = wall.GetVector("_StoneBCalibration");
            material.SetVector("_Calibration", new Vector4(calibration.z, 0f, 0f, 0f));
            material.SetColor("_Tint", wall.GetColor("_StoneBColor"));
            material.SetFloat("_Saturation", wall.GetFloat("_StoneBSaturation"));
            material.SetFloat("_NormalStrength", wall.GetFloat("_StoneBNormalStrength"));
            material.SetFloat("_TriplanarTile", wall.GetFloat("_StoneBTile"));
            Color moss = wall.GetColor("_MossColor");
            material.SetColor("_MossColor", moss);
            material.SetVector("_MossAverage", wall.GetVector("_MossAverage"));

            // Stone as on the wall, a little more varied from block to block.
            material.SetFloat("_Variation", 0.14f);
            material.SetFloat("_Smoothness", 0.8f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_MossAmount", 1f);
            material.SetFloat("_Porosity", 1f);
            material.SetFloat("_WetDarkening", 0.55f);
            material.SetFloat("_WetSmoothness", 0.62f);
            material.SetFloat("_Rubble", 1f);
            material.EnableKeyword("_RUBBLE");
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---- Textures and materials ----

        private static int ApplyTextureImport(string folder)
        {
            int changed = 0;
            if (!AssetDatabase.IsValidFolder(folder))
            {
                return 0;
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                {
                    continue;
                }

                string name = Path.GetFileNameWithoutExtension(path);
                bool normal = name.Contains("_nor_gl");
                bool data = name.Contains("_arm") || name.Contains("_alpha") || name.Contains("_opacity");

                string before = EditorJsonUtility.ToJson(importer);
                importer.textureShape = TextureImporterShape.Texture2D;
                importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = !normal && !data;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.mipmapEnabled = true;
                importer.isReadable = false;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = TextureSize;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                if (EditorJsonUtility.ToJson(importer) != before)
                {
                    importer.SaveAndReimport();
                    changed++;
                }
            }

            return changed;
        }

        private static bool HasTextures(string folder, string baseName, string variant)
        {
            return FindTexture(folder, baseName + variant, "diff") != null;
        }

        private static Material BuildMaterial(Shader shader, string folder, string baseName, string variant, Family family, string materialName = null)
        {
            string prefix = baseName + variant;
            string albedo = FindTexture(folder, prefix, "diff");
            string normal = FindTexture(folder, prefix, "nor_gl");
            string mask = FindTexture(folder, prefix, "arm");
            if (albedo == null || normal == null || mask == null)
            {
                throw new FileNotFoundException($"Textures of {prefix} not found in {folder}/textures.");
            }

            string path = MaterialFolder + "/" + (materialName ?? "M_Prop_" + prefix) + ".mat";
            Material material = WorldMaterialBuilder.LoadOrCreateMaterial(path, shader);
            WorldMaterialBuilder.ResetToShaderDefaults(material);
            material.SetTexture("_BaseMap", WorldMaterialBuilder.LoadTexture(albedo));
            material.SetTexture("_NormalMap", WorldMaterialBuilder.LoadTexture(normal));
            material.SetTexture("_MaskMap", WorldMaterialBuilder.LoadTexture(mask));
            material.SetVector("_Calibration", new Vector4(WorldMaskPacker.AverageLinearLuminance(albedo), 0f, 0f, 0f));

            foreach ((string property, object value) in s_families[family])
            {
                if (value is Color color)
                {
                    material.SetColor(property, color);
                }
                else
                {
                    material.SetFloat(property, (float)value);
                }
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material BuildEffectMaterial(Shader shader, string name, params (string property, float value)[] floats)
        {
            Material material = WorldMaterialBuilder.LoadOrCreateMaterial(MaterialFolder + "/" + name + ".mat", shader);
            WorldMaterialBuilder.ResetToShaderDefaults(material);
            foreach ((string property, float value) in floats)
            {
                material.SetFloat(property, value);
            }

            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        // textures/<prefix>_<map>_<1k|2k>.<jpg|png>
        private static string FindTexture(string folder, string prefix, string map)
        {
            string textures = folder + "/textures";
            if (!Directory.Exists(textures))
            {
                return null;
            }

            foreach (string file in Directory.GetFiles(textures))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (file.EndsWith(".meta", StringComparison.Ordinal))
                {
                    continue;
                }

                if (Regex.IsMatch(name, "^" + Regex.Escape(prefix) + "_" + Regex.Escape(map) + @"_\dk$"))
                {
                    return file.Replace('\\', '/');
                }
            }

            return null;
        }

        private static string FindSingle(string folder, string pattern)
        {
            string[] files = Directory.GetFiles(folder, pattern);
            if (files.Length != 1)
            {
                throw new FileNotFoundException($"Expected one {pattern} in {folder}, found {files.Length}.");
            }

            return files[0].Replace('\\', '/');
        }

        private static AudioClip LoadClip(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets(name + " t:AudioClip", new[] { AudioFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == name)
                {
                    return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
            }

            return null;
        }
    }
}
