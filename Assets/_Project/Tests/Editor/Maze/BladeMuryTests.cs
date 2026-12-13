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
    /// Blade Mury (docs/krainy/blade_mury.md): the profile and atmosphere numbers, the
    /// pale dressing (every model placed, the prop budget, no solid pale prop in a
    /// corridor so the 1.6 m lane is clear by construction), the catalog kept in step
    /// with the built prop set, and the regression that the lands above it did not
    /// move: golden layout checksums (<see cref="RegionData.Checksum"/>) and dressing
    /// hashes of regions in rows 7-10 under muse10's Popielisko mapping. Blade Mury
    /// changed no code path those rows take (LandMap rows up to 10 are verbatim, the
    /// dressing hooks are gated on the new land), and the pre-existing goldens of
    /// rows 0-6 in PopieliskoTests and of row 7 in AnomalyTests still pass unchanged;
    /// these rows 7-10 values guard the deep mapping from here on. The dressing hash
    /// covers every planned prop by kind name, the same fields as in PopieliskoTests.
    /// </summary>
    public sealed class BladeMuryTests
    {
        private static readonly int[] s_seeds = { 1977, 42, -42 };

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
            LandProfile profile = LandProfiles.Of(LandKind.BladeMury);
            Assert.That(profile.Land, Is.EqualTo(LandKind.BladeMury));
            Assert.That(profile.HasStandingWater, Is.False);
            Assert.That(profile.UsesDryGround, Is.False, "pale paving with bone dust, not litter (sheet §2)");
            Assert.That(profile.Underfoot, Is.EqualTo(GroundCover.Paving));
            Assert.That(profile.StoneTint, Is.EqualTo(new Color(1.75f, 1.63f, 1.47f, 1f)), "second look (muse27): the product with the clean scan base (0.47, 0.49, 0.51) lands near (0.82, 0.80, 0.75), bleached limestone with the scan's joints left darker (sheet §2 note)");
            Assert.That(profile.StoneSaturation, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(profile.MossAmount, Is.EqualTo(0f).Within(1e-6f), "no moss at all, so no dark moss film stains the chalk");
            Assert.That(profile.LichenAmount, Is.EqualTo(0.45f).Within(1e-6f));
            Assert.That(profile.GrassAmount, Is.EqualTo(0.06f).Within(1e-6f));
            Assert.That(profile.Forest, Is.Null, "the dressing is the pale dressing, not the forest's");
            Assert.That(profile.EnemySpotScale, Is.EqualTo(0.5f).Within(1e-6f), "empty: the land of Ono");
            Assert.That(profile.GreatTreeScale, Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void TheCatalog_MatchesTheBuiltPropSet()
        {
            PropSet set = Resources.Load<PropSet>(PropSet.ResourcePath);
            Assert.That(set, Is.Not.Null, "run Tools/Labyrinth/Build Prop Set");
            var kinds = new List<PropKind>();
            for (PropKind kind = PropKind.BladeBonePileSmall; kind <= PropKind.BladeClothStrips; kind++) kinds.Add(kind);
            kinds.Add(PropKind.BladeOssuaryPanelB);
            kinds.Add(PropKind.BladeOssuaryPanelC);
            foreach (PropKind kind in kinds)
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

            // Collisions of sheet §5: only the sarcophagi and the stele are solid.
            Assert.That(PropCatalog.Get(PropKind.BladeSarcophagusClosed).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.BladeSarcophagusClosed).ColliderShrink, Is.EqualTo(new Vector2(0.92f, 1f)));
            Assert.That(PropCatalog.Get(PropKind.BladeSarcophagusOpen).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.BladeShrineStele).Solid, Is.True);
            Assert.That(PropCatalog.Get(PropKind.BladeShrineStele).ColliderShrink, Is.EqualTo(new Vector2(0.85f, 1f)));
            foreach (PropKind kind in new[]
            {
                PropKind.BladeBonePileSmall, PropKind.BladeBonePileMedium, PropKind.BladeBonePileLarge,
                PropKind.BladeOssuaryPanel, PropKind.BladeOssuaryPanelB, PropKind.BladeOssuaryPanelC,
                PropKind.BladePaleFlowers, PropKind.BladeDustDrift, PropKind.BladeClothStrips,
            })
            {
                Assert.That(PropCatalog.Get(kind).Solid, Is.False, kind.ToString());
            }
        }

        [Test]
        public void TheDressing_PlacesEveryModel_AndKeepsTheBudget()
        {
            var total = new Dictionary<PropKind, int>();
            foreach (int seed in s_seeds)
            {
                RegionBundle bundle = FindBladeMury(seed);
                RegionData region = bundle.Region;
                Assert.That(region.Land, Is.EqualTo(LandKind.BladeMury));
                Assert.That(region.Water, Is.Null);

                RegionDressing plan = bundle.Dressing;
                Assert.That(ChamberDresser.Plan(region).ComputeChecksum(), Is.EqualTo(plan.ComputeChecksum()), "the same seed dresses the same");

                int pale = 0;
                for (PropKind kind = PropKind.BladeBonePileSmall; kind <= PropKind.BladeClothStrips; kind++)
                {
                    int n = plan.Count(kind);
                    pale += n;
                    total[kind] = (total.TryGetValue(kind, out int soFar) ? soFar : 0) + n;
                }

                // The everyday kinds are in every region; the rare landmarks are
                // checked over the three seeds below.
                Assert.That(plan.Count(PropKind.BladeBonePileSmall), Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.BladeOssuaryPanel), Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.BladeOssuaryPanelB), Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.BladeOssuaryPanelC), Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.BladePaleFlowers), Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.BladeDustDrift), Is.Positive, "seed " + seed);
                Assert.That(plan.Count(PropKind.BladeClothStrips), Is.Positive, "seed " + seed);

                // The prop budget of the land: rich like Popielisko, not runaway.
                Assert.That(plan.Props.Count, Is.InRange(2500, 5000), "props in a Blade Mury region, seed " + seed);
                Assert.That(pale, Is.GreaterThan(1000), "pale props in a Blade Mury region, seed " + seed);
            }

            for (PropKind kind = PropKind.BladeBonePileSmall; kind <= PropKind.BladeClothStrips; kind++)
            {
                Assert.That(total[kind], Is.Positive, kind + " placed in at least one of the three regions");
            }
        }

        [TestCase(1977)]
        [TestCase(42)]
        [TestCase(-42)]
        public void Corridors_KeepThePaleLaneClear(int seed)
        {
            RegionBundle bundle = FindBladeMury(seed);
            int corridorPale = 0, corridorPanels = 0, corridorCloth = 0;

            foreach (PropPlacement prop in bundle.Dressing.Props)
            {
                bool paleKind = (prop.Kind >= PropKind.BladeBonePileSmall && prop.Kind <= PropKind.BladeClothStrips)
                    || prop.Kind == PropKind.BladeOssuaryPanelB || prop.Kind == PropKind.BladeOssuaryPanelC;
                if (prop.Chamber >= 0 || !paleKind)
                {
                    continue;
                }

                corridorPale++;
                if (prop.Kind == PropKind.BladeOssuaryPanel || prop.Kind == PropKind.BladeOssuaryPanelB
                    || prop.Kind == PropKind.BladeOssuaryPanelC) corridorPanels++;
                if (prop.Kind == PropKind.BladeClothStrips) corridorCloth++;

                // Nothing pale in a corridor is solid (sheet §5): the sarcophagi and
                // the stele stand only in chambers, so the 1.6 m lane down the middle
                // (ChamberDresser.PaleLane) is clear of this land's props by
                // construction; the panel's 0.16 m of pride is covered by the wall.
                Assert.That(prop.Solid, Is.False, $"{prop.Kind} at {prop.Position} is solid in a corridor");
            }

            Assert.That(corridorPale, Is.GreaterThan(500), "corridor pale props were actually checked");
            Assert.That(corridorPanels, Is.Positive, "ossuary panels stand in corridor wall faces too");
            Assert.That(corridorCloth, Is.Positive, "cloth strips hang in corridors too");
            Assert.That(ChamberDresser.PaleLane, Is.EqualTo(1.6f).Within(1e-6f));
        }

        // Rows 7-10 under muse10's mapping (Popielisko rows and the row-10 deep mix),
        // captured with AgentScripts/muse11/probe.cs. Blade Mury begins at row 11 and
        // must not move a single wall or prop above it.
        private static readonly (int seed, int x, int y, ulong layout, ulong dressing, int props)[] s_golden =
        {
            (1977, 0, 7, 2152990300062333132UL, 8966393053860634650UL, 3691),
            (1977, -1, 9, 13529326322378121923UL, 6401985918518616359UL, 3577),
            (1977, 2, 10, 4714168836595202031UL, 8959322253529858217UL, 2052),
            (42, 0, 7, 6091442376271285821UL, 9306811135685692929UL, 3646),
            (42, -1, 9, 13200852279669669792UL, 6629256339860097110UL, 2149),
            (42, 2, 10, 18401208418208186388UL, 18360818617553583031UL, 2138),
            (-42, 0, 7, 3494769761668865458UL, 18024869376976396943UL, 3954),
            (-42, -1, 9, 2602553999151983494UL, 3538258043284112397UL, 3959),
            (-42, 2, 10, 9312086435101371665UL, 16338036382055590615UL, 2044),
        };

        [Test]
        public void TheLandsAbove_GenerateExactlyAsBefore()
        {
            foreach ((int seed, int x, int y, ulong layout, ulong dressing, int props) in s_golden)
            {
                var coords = new Vector2Int(x, y);
                RegionBundle bundle = RegionBundle.Generate(seed, coords, null);
                string where = $"seed {seed}, region {coords} ({bundle.Region.Land})";
                Assert.That(bundle.Region.Land, Is.Not.EqualTo(LandKind.BladeMury), where);
                Assert.That(bundle.Region.Checksum, Is.EqualTo(layout), "layout of " + where);
                Assert.That(bundle.Dressing.Props.Count, Is.EqualTo(props), "prop count of " + where);
                Assert.That(StableDressingHash(bundle.Dressing), Is.EqualTo(dressing), "dressing of " + where);
            }
        }

        private static RegionBundle FindBladeMury(int seed)
        {
            var coords = new Vector2Int(0, 11);
            while (coords.x < 64 && LandMap.Of(seed, coords) != LandKind.BladeMury) coords.x++;
            Assert.That(LandMap.Of(seed, coords), Is.EqualTo(LandKind.BladeMury), "a Blade Mury region in row 11");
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
