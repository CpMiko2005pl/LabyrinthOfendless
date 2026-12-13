using System.Collections.Generic;
using LabyrinthOfEndless.Barriers;
using LabyrinthOfEndless.Captives;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Notes;
using LabyrinthOfEndless.Trade;
using LabyrinthOfEndless.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Multiplayer
{
    /// <summary>
    /// Two computers build the same world from the same seed (docs/multiplayer.md): two
    /// independent runs, in different orders, give the same regions, props, loot places, routes
    /// and the same places for traps, cages, notes, traders and barriers.
    /// </summary>
    public sealed class WorldAgreementTests
    {
        private const int Seed = 1977;

        // One region of every land, from the start to the Depth (rows 0, 1, 2, 4, 7, 11, 16).
        private static readonly Vector2Int[] Regions =
        {
            new Vector2Int(0, 0), new Vector2Int(1, 1), new Vector2Int(-1, 2), new Vector2Int(0, 4),
            new Vector2Int(2, 7), new Vector2Int(0, 11), new Vector2Int(1, 16),
        };

        private static Dictionary<Vector2Int, string> Run(IEnumerable<Vector2Int> order, int version)
        {
            var settings = new RegionSettings();
            var result = new Dictionary<Vector2Int, string>();
            foreach (Vector2Int coordinates in order)
            {
                RegionBundle bundle = RegionBundle.Generate(Seed, coordinates, version, settings);
                result[coordinates] = Describe(bundle);
            }

            return result;
        }

        // Everything the players must agree on, as one line per region.
        private static string Describe(RegionBundle bundle)
        {
            var text = new System.Text.StringBuilder();
            text.Append("sum=").Append(RegionChecksum.Of(bundle));
            text.Append(" route=").Append(bundle.Region.MainRoute.Count);
            text.Append(" loot=").Append(bundle.Region.LootNodes.Count);
            text.Append(" props=").Append(bundle.Dressing.Props.Count);

            foreach (TrapSite trap in TrapSites.Plan(bundle, Vector2.zero)) text.Append(" t").Append(trap.Id);
            foreach (CaptiveSite cage in CaptiveSites.Plan(bundle)) text.Append(" c").Append(cage.Id);
            foreach (NoteSite note in NoteSites.Plan(bundle)) text.Append(" n").Append(note.Id);
            foreach (BarrierSite barrier in BarrierSites.Pick(bundle)) text.Append(" b").Append(barrier.Id);
            if (TraderSites.TryPick(bundle, out TraderSite trader)) text.Append(" h").Append(trader.Node);
            return text.ToString();
        }

        [Test]
        public void TwoIndependentRuns_InDifferentOrders_AgreeOnEveryRegion()
        {
            Dictionary<Vector2Int, string> first = Run(Regions, 0);

            var reversed = new List<Vector2Int>(Regions);
            reversed.Reverse();
            reversed.Insert(3, new Vector2Int(5, 3)); // an unrelated region in between must not leak into the others
            Dictionary<Vector2Int, string> second = Run(reversed, 0);

            foreach (Vector2Int region in Regions)
            {
                Assert.AreEqual(first[region], second[region], $"region {region} differs between two runs with seed {Seed}");
            }
        }

        [Test]
        public void ShiftedRegion_AgreesWithItselfAndDiffersFromItsOldLayout()
        {
            var settings = new RegionSettings();
            Vector2Int region = new Vector2Int(1, 7);
            uint original = RegionChecksum.Of(Seed, region, 0, settings);
            uint shifted = RegionChecksum.Of(Seed, region, 1, settings);

            Assert.AreEqual(shifted, RegionChecksum.Of(Seed, region, 1, settings));
            Assert.AreNotEqual(original, shifted, "a rebuilt region must not pass for its old layout");
            Assert.AreNotEqual(original, RegionChecksum.Of(Seed + 1, region, 0, settings), "another seed is another world");
        }
    }
}
