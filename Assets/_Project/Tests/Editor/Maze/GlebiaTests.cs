using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Lands;
using LabyrinthOfEndless.Maze.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    /// <summary>
    /// Glebia (docs/krainy/glebia.md): the profile and vein numbers, the vein emission
    /// staying zero in every other land, the deep dressing (every model placed, the
    /// prop budget, the 1.5 m lane of straight corridors, the floating clusters over
    /// the wall tops), the catalog kept in step with the built prop set, and the
    /// regression that all the shallower lands did not move: golden layout checksums
    /// (<see cref="RegionData.Checksum"/>) and dressing hashes of regions in rows
    /// 11-15 under muse11's Blade Mury mapping, captured before Glebia was integrated
    /// (AgentScripts/muse13/probe.cs). Rows 0-6 stay guarded by PopieliskoTests and
    /// rows 7-10 by BladeMuryTests; LandMap rows up to 15 are verbatim and every
    /// dressing hook is gated on the new land. The dressing hash is the same stable
    /// one as in PopieliskoTests.
    /// </summary>
    public sealed class GlebiaTests
    {
        private static readonly int[] s_seeds = { 1977, 42, -42 };

        // Every deep kind: the first look's seven (83-89) and the second look's
        // variants (94-97; 90-93 are other lands'), so a plain range will not do.
        private static readonly PropKind[] s_deepKinds =
        {
            PropKind.GlebiaShardSmall, PropKind.GlebiaShard, PropKind.GlebiaSpikeCluster,
            PropKind.GlebiaMonolith, PropKind.GlebiaFloating, PropKind.GlebiaArch, PropKind.GlebiaPool,
            PropKind.GlebiaSpikeFan, PropKind.GlebiaSpikeBroken,
            PropKind.GlebiaMonolithLean, PropKind.GlebiaMonolithSplit,
        };

        private static readonly PropKind[] s_spikeKinds =
            { PropKind.GlebiaSpikeCluster, PropKind.GlebiaSpikeFan, PropKind.GlebiaSpikeBroken };

        private static readonly PropKind[] s_monolithKinds =
            { PropKind.GlebiaMonolith, PropKind.GlebiaMonolithLean, PropKind.GlebiaMonolithSplit };

        private static bool IsDeep(PropKind kind)
        {
            for (int i = 0; i < s_deepKinds.Length; i++)
            {
                if (s_deepKinds[i] == kind) return true;
            }

            return false;
        }

        [SetUp]
        public void NoForcedLand()
        {
            LandMap.HomeOverride = null;
        }

        [TearDown]
        public void RestoreLand()
        {
            LandMap.HomeOverride = null;
        }

        [Test]
        public void TheProfile_HasTheSheetsNumbers()
        {
            LandProfile profile = LandProfiles.Of(LandKind.Glebia);
            Assert.That(profile.Land, Is.EqualTo(LandKind.Glebia));
            Assert.That(profile.HasStandingWater, Is.False, "the black pools are props, not flooded regions (sheet §2)");
            Assert.That(profile.UsesDryGround, Is.False);
            Assert.That(profile.Underfoot, Is.EqualTo(GroundCover.Paving));
            Assert.That(profile.StoneTint, Is.EqualTo(new Color(0.50f, 0.53f, 0.57f, 1f)), "black, cold stone; the sheet's 0.20 read as night against the scan base (sheet §2 note), and muse13's blue lift (0.42, 0.48, 0.60) read as saturated blue paint under the land's light (second look, muse26)");
            Assert.That(profile.StoneSaturation, Is.EqualTo(0.05f).Within(1e-6f));
            Assert.That(profile.MossAmount, Is.EqualTo(0f).Within(1e-6f), "nothing living on the walls (second look)");
            Assert.That(profile.LichenAmount, Is.EqualTo(0f).Within(1e-6f), "nothing living on the walls (second look)");
            Assert.That(profile.WetBase, Is.EqualTo(1.80f).Within(1e-6f), "wet high up the walls");
            Assert.That(profile.PuddleLevel, Is.EqualTo(0.60f).Within(1e-6f));
            Assert.That(profile.GrassAmount, Is.EqualTo(0f).Within(1e-6f), "nothing grows");
            Assert.That(profile.FernAmount, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(profile.Forest, Is.Null, "the dressing is the deep dressing, not the forest's");
            Assert.That(profile.EnemySpotScale, Is.EqualTo(1.8f).Within(1e-6f), "all threats at once");
            Assert.That(profile.GreatTreeScale, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(profile.VeinIntensity, Is.EqualTo(0.38f).Within(1e-6f), "vein strength; the sheet's 1.35 at a 3 m tile webbed every wall (sheet §1 note), 0.8 at 8 m and 0.5 at 16 m still a wall of squiggles (gpt2, fourth trial; muse21 rounds 1-2); the sparser v2 map and the shader's noise gate take it back up a little (muse26)");
            Assert.That(profile.SoilCover, Is.EqualTo(0f).Within(1e-6f), "no soil closes over the slabs (second look)");
            Assert.That(profile.SoilLeaves, Is.EqualTo(0f).Within(1e-6f), "no leaf litter anywhere (second look)");
            Assert.That(profile.MudAmount, Is.EqualTo(0f).Within(1e-6f), "black slabs and puddles, no mud (second look)");
            Assert.That(profile.VeinColor, Is.EqualTo(new Color(0.55f, 1.5f, 1.7f, 1f)));
            Assert.That(profile.VeinTile, Is.EqualTo(5f).Within(1e-6f), "metres per tile; a wider tile only thickens the lines (uv / VeinTile), so round 2 goes narrower for hair-thin veins");
        }

        [Test]
        public void TheVeins_GlowOnlyInGlebia()
        {
            MazeVisualSettings settings = Resources.Load<MazeVisualSettings>(MazeVisualSettings.ResourcePath);
            Assert.That(settings, Is.Not.Null, "run Tools/Labyrinth/Build World Materials");
            Assert.That(settings.WallMaterial, Is.Not.Null);
            Assert.That(settings.WallMaterial.HasProperty("_VeinIntensity"), Is.True, "the wall shader carries the vein slot");
            Assert.That(settings.WallMaterial.GetTexture("_VeinEmissive"), Is.Not.Null, "the builder binds the vein map");

            foreach (LandKind land in System.Enum.GetValues(typeof(LandKind)))
            {
                LandProfile profile = LandProfiles.Of(land);
                float expected = land == LandKind.Glebia ? 0.38f : 0f;

                var wall = new Material(settings.WallMaterial) { hideFlags = HideFlags.HideAndDontSave };
                profile.ApplyToWall(wall);
                float wallIntensity = wall.GetFloat("_VeinIntensity");
                Object.DestroyImmediate(wall);
                Assert.That(wallIntensity, Is.EqualTo(expected).Within(1e-6f),
                    land + ": every land but Glebia renders with zero emission, exactly as before");

                var ground = new Material(settings.GroundMaterial) { hideFlags = HideFlags.HideAndDontSave };
                profile.ApplyToGround(ground);
                float groundIntensity = ground.GetFloat("_VeinIntensity");
                Object.DestroyImmediate(ground);
                Assert.That(groundIntensity, Is.EqualTo(expected).Within(1e-6f), land + " ground");
            }
        }

        [Test]
        public void TheGround_HasNoSoilOrLeavesInGlebia_AndIsUntouchedElsewhere()
        {
            MazeVisualSettings settings = Resources.Load<MazeVisualSettings>(MazeVisualSettings.ResourcePath);
            Assert.That(settings, Is.Not.Null, "run Tools/Labyrinth/Build World Materials");
            Assert.That(settings.GroundMaterial, Is.Not.Null);
            float ownSoilCover = settings.GroundMaterial.GetFloat("_SoilCover");
            float ownSoilLeaves = settings.GroundMaterial.GetFloat("_SoilLeaves");
            Color ownSlab = settings.GroundMaterial.GetColor("_SlabColor");
            Assert.That(ownSoilLeaves, Is.GreaterThan(0f), "the shared ground material does carry leaf litter on its soil, or the Glebia zero below proves nothing");

            foreach (LandKind land in System.Enum.GetValues(typeof(LandKind)))
            {
                var ground = new Material(settings.GroundMaterial) { hideFlags = HideFlags.HideAndDontSave };
                LandProfiles.Of(land).ApplyToGround(ground);
                if (land == LandKind.Glebia)
                {
                    // The autumn floor of look_glebia_day_v2: every road to leaves,
                    // soil and mud in the ground shader is closed here.
                    Assert.That(ground.GetFloat("_SoilCover"), Is.EqualTo(0f).Within(1e-6f), "no soil over the slabs");
                    Assert.That(ground.GetFloat("_SoilLeaves"), Is.EqualTo(0f).Within(1e-6f), "no litter on the soil");
                    Assert.That(ground.GetFloat("_LeavesAtWalls"), Is.EqualTo(0f).Within(1e-6f));
                    Assert.That(ground.GetFloat("_LeavesScatter"), Is.EqualTo(0f).Within(1e-6f));
                    Assert.That(ground.GetFloat("_LeavesCover"), Is.EqualTo(0f).Within(1e-6f));
                    Assert.That(ground.GetFloat("_MudAmount"), Is.EqualTo(0f).Within(1e-6f), "no brown mud");
                }
                else if (LandProfiles.Of(land).SoilCover < 0f && LandProfiles.Of(land).SoilLeaves < 0f)
                {
                    // A land that leaves the new fields at their defaults must render
                    // exactly as before them; a land that sets them on purpose is its
                    // owner's own look pass, not this test's business.
                    Assert.That(ground.GetFloat("_SoilCover"), Is.EqualTo(ownSoilCover).Within(1e-6f), land + ": the soil fields must not move another land's ground");
                    Assert.That(ground.GetFloat("_SoilLeaves"), Is.EqualTo(ownSoilLeaves).Within(1e-6f), land.ToString());
                    Color slab = ground.GetColor("_SlabColor");
                    Assert.That(slab.r, Is.EqualTo(ownSlab.r).Within(1e-4f), land + ": the ground tint defaults to white");
                    Assert.That(slab.g, Is.EqualTo(ownSlab.g).Within(1e-4f), land.ToString());
                    Assert.That(slab.b, Is.EqualTo(ownSlab.b).Within(1e-4f), land.ToString());
                }

                Object.DestroyImmediate(ground);
            }
        }

        [Test]
        public void TheCatalog_MatchesTheBuiltPropSet()
        {
            PropSet set = Resources.Load<PropSet>(PropSet.ResourcePath);
            Assert.That(set, Is.Not.Null, "run Tools/Labyrinth/Build Prop Set");
            foreach (PropKind kind in s_deepKinds)
            {
                PropModel model = set.GetModel(kind);
                Assert.That(model, Is.Not.Null, kind.ToString());
                Assert.That(model.IsValid, Is.True, kind.ToString());
                Vector3 size = model.Bounds.size;
                Vector3 catalogued = PropCatalog.Get(kind).Size;
                Assert.That(size.x, Is.EqualTo(catalogued.x).Within(0.02f), kind + " width");
                Assert.That(size.y, Is.EqualTo(catalogued.y).Within(0.02f), kind + " height");
                Assert.That(size.z, Is.EqualTo(catalogued.z).Within(0.02f), kind + " depth");
            }

            // Collisions of sheet §3.
            Assert.That(PropCatalog.Get(PropKind.GlebiaShardSmall).Solid, Is.False);
            Assert.That(PropCatalog.Get(PropKind.GlebiaShard).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.GlebiaShard).ColliderShrink, Is.EqualTo(new Vector2(0.6f, 1f)), "solid at its base");
            Assert.That(PropCatalog.Get(PropKind.GlebiaSpikeCluster).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.GlebiaSpikeCluster).ColliderShrink, Is.EqualTo(new Vector2(0.35f, 1f)), "only the middle spike");
            Assert.That(PropCatalog.Get(PropKind.GlebiaSpikeFan).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.GlebiaSpikeBroken).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.GlebiaMonolith).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.GlebiaMonolithLean).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.GlebiaMonolithSplit).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.GlebiaFloating).Solid, Is.False, "over the wall tops, no collider in the walk space");
            Assert.That(PropCatalog.Get(PropKind.GlebiaArch).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.GlebiaPool).Solid, Is.False, "shallow water, walked through");
        }

        [Test]
        public void TheDressing_PlacesEveryModel_AndKeepsTheBudget()
        {
            var total = new Dictionary<PropKind, int>();
            foreach (int seed in s_seeds)
            {
                RegionBundle bundle = FindGlebia(seed);
                RegionData region = bundle.Region;
                Assert.That(region.Land, Is.EqualTo(LandKind.Glebia));
                Assert.That(region.Water, Is.Null);

                RegionDressing plan = bundle.Dressing;
                Assert.That(ChamberDresser.Plan(region).ComputeChecksum(), Is.EqualTo(plan.ComputeChecksum()), "the same seed dresses the same");

                int deep = 0;
                foreach (PropKind kind in s_deepKinds)
                {
                    int n = plan.Count(kind);
                    deep += n;
                    total[kind] = (total.TryGetValue(kind, out int soFar) ? soFar : 0) + n;
                }

                // The everyday kinds are in every region; the three spike silhouettes
                // share one rate, so the family is checked per region and each
                // silhouette over the three seeds. The monoliths stay rare landmarks.
                Assert.That(plan.Count(PropKind.GlebiaShardSmall), Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.GlebiaShard), Is.Positive, "seed " + seed);
                int spikes = 0;
                foreach (PropKind kind in s_spikeKinds) spikes += plan.Count(kind);
                Assert.That(spikes, Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.GlebiaArch), Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.GlebiaPool), Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.GlebiaFloating), Is.InRange(1, 2),
                    "every region hangs at least one cluster over its walls: the first look drew none to two and a third of regions came up empty (gpt2 counted 0 of 4335 props; muse26)");

                // The prop budget of the land: in line with Blade Mury, not runaway.
                Assert.That(plan.Props.Count, Is.InRange(2500, 5000), "props in a Glebia region, seed " + seed);
                Assert.That(deep, Is.GreaterThan(1000), "deep props in a Glebia region, seed " + seed);
            }

            foreach (PropKind kind in s_deepKinds)
            {
                bool monolith = false;
                foreach (PropKind m in s_monolithKinds) monolith |= m == kind;
                if (monolith)
                {
                    continue; // the rare monolith silhouettes are covered as a family below
                }

                Assert.That(total[kind], Is.Positive, kind + " placed in at least one of the three regions");
            }

            int monolithVariants = 0;
            int monoliths = 0;
            foreach (PropKind kind in s_monolithKinds)
            {
                monoliths += total[kind];
                if (total[kind] > 0) monolithVariants++;
            }

            Assert.That(monoliths, Is.Positive, "monoliths placed over the three regions");
            Assert.That(monolithVariants, Is.GreaterThanOrEqualTo(2), "more than one monolith silhouette is in use over the three regions");
        }

        [TestCase(1977)]
        [TestCase(42)]
        [TestCase(-42)]
        public void StraightCorridors_KeepTheDeepLaneClear(int seed)
        {
            RegionBundle bundle = FindGlebia(seed);
            RegionData region = bundle.Region;
            float halfCell = MazeMetrics.CellSize * 0.5f;
            int checkedSolids = 0;

            foreach (PropPlacement prop in bundle.Dressing.Props)
            {
                if (prop.Chamber >= 0 || !prop.Solid || !IsDeep(prop.Kind))
                {
                    continue;
                }

                Vector2Int node = region.WorldToNode(region.RegionToWorld(prop.Position));
                int openMask = 0;
                for (int d = 0; d < 4; d++)
                {
                    if (region.IsOpen(node, (MazeDirection)d)) openMask |= 1 << d;
                }

                if (openMask != 0b0101 && openMask != 0b1010)
                {
                    continue;
                }

                Vector3 centre3 = region.GetNodeCenter(node);
                var centre = new Vector2(centre3.x, centre3.z);
                Vector2 across = openMask == 0b0101 ? Vector2.right : Vector2.up;
                PropFootprint footprint = prop.Footprint;
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i < 4; i++)
                {
                    Vector2 corner = footprint.Center
                        + footprint.Axis * ((i & 1) == 0 ? footprint.HalfLength : -footprint.HalfLength)
                        + footprint.Side * ((i & 2) == 0 ? footprint.HalfWidth : -footprint.HalfWidth);
                    float a = Vector2.Dot(corner - centre, across);
                    lo = Mathf.Min(lo, a);
                    hi = Mathf.Max(hi, a);
                }

                float lane = Mathf.Max(lo + halfCell, halfCell - hi);
                Assert.That(lane, Is.GreaterThanOrEqualTo(ChamberDresser.DeepLane - 0.01f),
                    $"{prop.Kind} at {prop.Position} narrows the lane to {lane:F2} m");
                checkedSolids++;
            }

            Assert.That(checkedSolids, Is.GreaterThan(20), "solid deep props in straight corridors were actually checked");
            Assert.That(ChamberDresser.DeepLane, Is.EqualTo(1.5f).Within(1e-6f));
        }

        [TestCase(1977)]
        [TestCase(42)]
        [TestCase(-42)]
        public void TheFloatingClusters_HangOverTheWallTops(int seed)
        {
            RegionBundle bundle = FindGlebia(seed);
            RegionData region = bundle.Region;
            foreach (PropPlacement prop in bundle.Dressing.Props)
            {
                if (prop.Kind != PropKind.GlebiaFloating)
                {
                    continue;
                }

                Assert.That(prop.Solid, Is.False, "no collider in the walk space");
                Vector2Int tile = region.WorldToTile(new Vector3(prop.Position.x, 0f, prop.Position.z));
                Assert.That(region.IsWallTile(tile.x, tile.y), Is.True,
                    $"the cluster at {prop.Position} hangs over a wall, never over the lane");
                float top = region.GetWallHeight(tile.x, tile.y);
                float bottom = prop.Position.y - prop.Size.y * 0.5f;
                Assert.That(bottom, Is.GreaterThan(top), "its lowest fragment clears the wall top");
                Assert.That(prop.Position.y - top, Is.InRange(1.2f - 1e-3f, 2.5f + 1e-3f), "pivot at the wall top plus 1.2 to 2.5 m (sheet §3)");
            }
        }

        // Rows 11-15 under muse11's mapping (the Blade Mury band and its deep mix),
        // captured with AgentScripts/muse13/probe.cs before Glebia existed. Glebia
        // begins at row 16 and must not move a single wall or prop above it.
        private static readonly (int seed, int x, int y, ulong layout, ulong dressing, int props)[] s_golden =
        {
            (1977, 0, 11, 3799852134299800083UL, 8571605244930662621UL, 4383),
            (1977, -1, 13, 12584387011332357749UL, 843700890695141387UL, 3009),
            (1977, 2, 15, 15679076905190602423UL, 15375366062853876242UL, 3121),
            (42, 0, 11, 13387254629498137926UL, 1353199530739797712UL, 4200),
            (42, -1, 13, 4095970094932920930UL, 9571036343652297771UL, 3864),
            (42, 2, 15, 5080854453725920173UL, 13673618685683696458UL, 2550),
            (-42, 0, 11, 15056197943369522116UL, 15156281445434100183UL, 4394),
            (-42, -1, 13, 10508340501041721681UL, 8942011123174019296UL, 4093),
            (-42, 2, 15, 1944029571230596406UL, 10319205313447110831UL, 4452),
        };

        [Test]
        public void TheLandsAbove_GenerateExactlyAsBefore()
        {
            foreach ((int seed, int x, int y, ulong layout, ulong dressing, int props) in s_golden)
            {
                var coords = new Vector2Int(x, y);
                RegionBundle bundle = RegionBundle.Generate(seed, coords, null);
                string where = $"seed {seed}, region {coords} ({bundle.Region.Land})";
                Assert.That(bundle.Region.Land, Is.Not.EqualTo(LandKind.Glebia), where);
                Assert.That(bundle.Region.Checksum, Is.EqualTo(layout), "layout of " + where);
                Assert.That(bundle.Dressing.Props.Count, Is.EqualTo(props), "prop count of " + where);
                Assert.That(StableDressingHash(bundle.Dressing), Is.EqualTo(dressing), "dressing of " + where);
            }
        }

        private static RegionBundle FindGlebia(int seed)
        {
            var coords = new Vector2Int(0, 16);
            while (coords.x < 64 && LandMap.Of(seed, coords) != LandKind.Glebia) coords.x++;
            Assert.That(LandMap.Of(seed, coords), Is.EqualTo(LandKind.Glebia), "a Glebia region in row 16");
            return RegionBundle.Generate(seed, coords, null);
        }

        // The same stable dressing hash as PopieliskoTests: the kind hashed by name,
        // so renumbering the enum cannot fake a change.
        private static ulong StableDressingHash(RegionDressing dressing)
        {
            ulong hash = 14695981039346656037UL;
            IReadOnlyList<PropPlacement> props = dressing.Props;
            for (int i = 0; i < props.Count; i++)
            {
                PropPlacement p = props[i];
                uint kindHash = 2166136261u;
                string name = p.Kind.ToString();
                for (int k = 0; k < name.Length; k++) kindHash = unchecked((kindHash ^ name[k]) * 16777619u);
                hash = Mix(hash, kindHash | ((uint)p.Chamber << 8) | (p.Solid ? 1u << 30 : 0u) | (p.Lit ? 1u << 31 : 0u));
                hash = Mix(hash, Quantise(p.Position.x));
                hash = Mix(hash, Quantise(p.Position.y));
                hash = Mix(hash, Quantise(p.Position.z));
                hash = Mix(hash, Quantise(p.Rotation.x) ^ (Quantise(p.Rotation.y) << 16));
                hash = Mix(hash, Quantise(p.Rotation.z) ^ (Quantise(p.Rotation.w) << 16));
                hash = Mix(hash, Quantise(p.Size.x) ^ (Quantise(p.Size.y) << 10) ^ (Quantise(p.Size.z) << 20));
                hash = Mix(hash, p.Seed);
            }

            return hash;
        }

        private static uint Quantise(float value)
        {
            return unchecked((uint)Mathf.RoundToInt(value * 1000f));
        }

        private static ulong Mix(ulong hash, uint value)
        {
            unchecked
            {
                hash ^= value;
                hash *= 1099511628211UL;
                return hash;
            }
        }
    }
}
