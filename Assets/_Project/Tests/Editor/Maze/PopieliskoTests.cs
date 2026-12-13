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
    /// Popielisko (docs/krainy/popielisko.md): the profile numbers, the ashen dressing
    /// (every model placed, the 1.6 m lane of the straight corridors, the fire budgets,
    /// at most two gate frames), the catalog kept in step with the built prop set, and
    /// the regression that the shallower lands did not move: golden layout checksums
    /// (<see cref="RegionData.Checksum"/>) and dressing hashes of regions in rows 0-6,
    /// measured before the land was integrated. The dressing hash covers every planned
    /// prop (kind by name, so renumbering the enum cannot fake a change), its chamber,
    /// solidity, lit flag, position, rotation, size and seed — the same fields as
    /// <see cref="RegionDressing.ComputeChecksum"/>.
    /// </summary>
    public sealed class PopieliskoTests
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
            LandProfile profile = LandProfiles.Of(LandKind.Popielisko);
            Assert.That(profile.Land, Is.EqualTo(LandKind.Popielisko));
            Assert.That(profile.HasStandingWater, Is.False);
            Assert.That(profile.UsesDryGround, Is.True);
            Assert.That(profile.Underfoot, Is.EqualTo(GroundCover.Ash));
            Assert.That(profile.LitterDrift, Is.EqualTo(0.22f).Within(1e-6f), "ash drifts at the walls come from LitterDrift (sheet §6.2)");
            Assert.That(profile.UsesAshGround, Is.True, "the ash carpet lies on the ash ground material, not on dry leaves (second look pass)");
            Assert.That(profile.LeavesCover, Is.EqualTo(0.85f).Within(1e-6f), "the ash carpet plays on the leaves fields (sheet §2, §6.1)");
            Assert.That(profile.LeavesColor, Is.EqualTo(new Color(0.64f, 0.62f, 0.59f, 1f)));
            Assert.That(profile.LeavesSaturation, Is.EqualTo(0.03f).Within(1e-6f));
            Assert.That(profile.StoneTint, Is.EqualTo(new Color(0.62f, 0.58f, 0.54f, 1f)));
            Assert.That(profile.SootAmount, Is.GreaterThan(0f), "soot tongues and heat bleach on the walls (second look pass)");
            Assert.That(profile.GrassAmount, Is.EqualTo(0f).Within(1e-6f), "everything burnt: no grass");
            Assert.That(profile.FernAmount, Is.EqualTo(0f).Within(1e-6f), "everything burnt: no ferns");
            Assert.That(profile.IvyLeafShare, Is.EqualTo(0f).Within(1e-6f), "everything burnt: bare ivy stems only");
            Assert.That(profile.Forest, Is.Null, "the dressing is AshenDressing, not the forest's");
            Assert.That(profile.EnemySpotScale, Is.EqualTo(1.15f).Within(1e-6f));
        }

        [Test]
        public void TheCatalog_MatchesTheBuiltPropSet()
        {
            PropSet set = Resources.Load<PropSet>(PropSet.ResourcePath);
            Assert.That(set, Is.Not.Null, "run Tools/Labyrinth/Build Prop Set");
            for (PropKind kind = PropKind.AshBeamLean; kind <= PropKind.AshGateFrame; kind++)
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

            Assert.That(PropCatalog.TryGetFlameSocket(PropKind.AshCultBrazier, out Vector3 socket), Is.True);
            Assert.That(socket.y, Is.EqualTo(0.9f).Within(1e-6f), "the flame sits in the ember bed");
        }

        [TestCase(1977)]
        [TestCase(42)]
        [TestCase(-42)]
        public void TheDressing_PlacesEveryModel_AndKeepsTheBudgets(int seed)
        {
            RegionBundle bundle = FindPopielisko(seed);
            RegionData region = bundle.Region;
            Assert.That(region.Land, Is.EqualTo(LandKind.Popielisko));
            Assert.That(region.Water, Is.Null);

            RegionDressing plan = bundle.Dressing;
            Assert.That(ChamberDresser.Plan(region).ComputeChecksum(), Is.EqualTo(plan.ComputeChecksum()), "the same seed dresses the same");

            for (PropKind kind = PropKind.AshBeamLean; kind <= PropKind.AshGateFrame; kind++)
            {
                Assert.That(plan.Count(kind), Is.Positive, kind.ToString());
            }

            Assert.That(plan.Count(PropKind.AshGateFrame), Is.InRange(1, 2), "one or two burnt gate frames a region");

            int ash = 0, litFires = 0, litLights = 0, litBraziers = 0;
            foreach (PropPlacement prop in plan.Props)
            {
                if (prop.Kind >= PropKind.AshBeamLean && prop.Kind <= PropKind.AshGateFrame) ash++;
                if (!prop.Lit) continue;
                if (prop.Kind == PropKind.FirePit) litFires++;
                else litLights++;
                if (prop.Kind == PropKind.AshCultBrazier) litBraziers++;
            }

            Assert.That(litBraziers, Is.Positive, "a lit cult brazier to see at night");
            Assert.That(litFires, Is.LessThanOrEqualTo(ChamberDresser.MaxLitFires));
            Assert.That(litLights, Is.LessThanOrEqualTo(ChamberDresser.MaxLitLights), "the braziers burn only inside the light budget");

            // The prop budget of the land: richer than the bare lands, not runaway.
            Assert.That(plan.Props.Count, Is.InRange(2500, 4500), "props in a Popielisko region");
            Assert.That(ash, Is.GreaterThan(1000), "ashen props in a Popielisko region");
        }

        [TestCase(1977)]
        [TestCase(42)]
        [TestCase(-42)]
        public void StraightCorridors_KeepTheAshLaneClear(int seed)
        {
            RegionBundle bundle = FindPopielisko(seed);
            RegionData region = bundle.Region;
            float halfCell = MazeMetrics.CellSize * 0.5f;
            int checkedSolids = 0;

            foreach (PropPlacement prop in bundle.Dressing.Props)
            {
                if (prop.Chamber >= 0 || !prop.Solid || prop.Kind < PropKind.AshBeamLean || prop.Kind > PropKind.AshGateFrame)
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
                Assert.That(lane, Is.GreaterThanOrEqualTo(ChamberDresser.AshLane - 0.01f),
                    $"{prop.Kind} at {prop.Position} narrows the lane to {lane:F2} m");
                checkedSolids++;
            }

            Assert.That(checkedSolids, Is.GreaterThan(20), "solid ash props in straight corridors were actually checked");
        }

        // Golden values measured before Popielisko was integrated (rows 0-6, three seeds):
        // adding the land must not move a single wall or prop of the shallower lands.
        private static readonly (int seed, int x, int y, ulong layout, ulong dressing, int props)[] s_golden =
        {
            (1977, 0, 0, 1568003642436503028UL, 6962549667258742570UL, 1264),
            (1977, 0, 1, 6425547273421161014UL, 12604379321628677236UL, 1313),
            (1977, 1, 2, 1316831321634773245UL, 576904548017864649UL, 2865),
            (1977, 0, 4, 7665704656774039489UL, 10952536560942627467UL, 2021),
            (1977, -2, 6, 4603442842378366270UL, 13965460496396882360UL, 2251),
            (42, 0, 0, 2131857076574597269UL, 2066409469246082075UL, 1141),
            (42, 0, 1, 5567983515827087516UL, 6356094166204465263UL, 1346),
            (42, 1, 2, 14515531297173432863UL, 8190041527251879902UL, 3187),
            (42, 0, 4, 6114473863611454271UL, 1102903339329586188UL, 2250),
            (42, -2, 6, 10038045921366559433UL, 2503750233416597958UL, 2860),
            (-42, 0, 0, 6721825860424534623UL, 8514479308194449568UL, 1315),
            (-42, 0, 1, 14048069425337964970UL, 13969325766663391956UL, 1025),
            (-42, 1, 2, 5302642341168039444UL, 14842657095873695309UL, 2891),
            (-42, 0, 4, 6270150966099399666UL, 3856259068043861244UL, 3027),
            (-42, -2, 6, 15091449122439381204UL, 17152671015368782998UL, 2171),
        };

        [Test]
        public void TheShallowerLands_GenerateExactlyAsBefore()
        {
            foreach ((int seed, int x, int y, ulong layout, ulong dressing, int props) in s_golden)
            {
                var coords = new Vector2Int(x, y);
                RegionBundle bundle = RegionBundle.Generate(seed, coords, null);
                string where = $"seed {seed}, region {coords} ({bundle.Region.Land})";
                Assert.That(bundle.Region.Land, Is.Not.EqualTo(LandKind.Popielisko), where);
                Assert.That(bundle.Region.Checksum, Is.EqualTo(layout), "layout of " + where);
                Assert.That(bundle.Dressing.Props.Count, Is.EqualTo(props), "prop count of " + where);
                Assert.That(StableDressingHash(bundle.Dressing), Is.EqualTo(dressing), "dressing of " + where);
            }
        }

        private static RegionBundle FindPopielisko(int seed)
        {
            var coords = new Vector2Int(0, 7);
            while (coords.x < 64 && LandMap.Of(seed, coords) != LandKind.Popielisko) coords.x++;
            Assert.That(LandMap.Of(seed, coords), Is.EqualTo(LandKind.Popielisko), "a Popielisko region in row 7");
            return RegionBundle.Generate(seed, coords, null);
        }

        // RegionDressing.ComputeChecksum with the kind hashed by name instead of by
        // number, so neither side of the integration can hide a change in a renumbering.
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
