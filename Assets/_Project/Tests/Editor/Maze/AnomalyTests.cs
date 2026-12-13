using System.Linq;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    public sealed class AnomalyTests
    {
        private LandKind? _preview;

        [SetUp]
        public void UseDefaultHome()
        {
            _preview = LandMap.HomeOverride;
            LandMap.HomeOverride = null;
        }

        [TearDown]
        public void RestoreHomePreview() => LandMap.HomeOverride = _preview;

        // Captured from the generator before anomalies, including the last shallow row.
        // Rows 7 and 15 re-captured when Popielisko took over the deep rows (muse10):
        // (0, 7) is Popielisko now and (0, 15) Hunter Quarter, so their layouts changed
        // with the land; rows 0-6 are untouched (see PopieliskoTests for the golden set).
        // Row 15 re-captured again when Blade Mury took the rows from 11 (muse11):
        // (0, 15) is Blade Mury now; row 7 above still matches its Popielisko capture,
        // and rows 7-10 are guarded in BladeMuryTests.
        [TestCase(0, 17758007174888191709UL, LandKind.DeadForest)]
        [TestCase(0, 2131857076574597269UL, LandKind.OvergrownWalls)]
        [TestCase(1, 5567983515827087516UL)]
        [TestCase(7, 6091442376271285821UL)]
        [TestCase(15, 4301135569409680058UL)]
        public void ShallowLayoutsAreUnchanged(int row, ulong checksum, LandKind home = LandKind.OvergrownWalls)
        {
            // The first capture used the editor forest preview (extra enemy spots).
            LandMap.HomeOverride = home;
            var region = RegionGenerator.Generate(42, new Vector2Int(0, row));
            Assert.That(region.Checksum, Is.EqualTo(checksum));
            Assert.That(region.Chambers.Any(c => c.Kind == ChamberKind.Anomaly), Is.False);
        }

        [Test]
        public void VariantsReplayTheWakeRoomOrKeepTheFloorBare()
        {
            var home = RegionGenerator.Generate(42);
            var original = ChamberDresser.Plan(home).Props.Where(p => p.Chamber == home.StartChamber.Index).ToArray();
            int seen = 0;
            for (int i = 0; i < 100 && seen != 14; i++)
            {
                var region = RegionGenerator.Generate(42, new Vector2Int(i, 16));
                var room = region.Chambers.SingleOrDefault(c => c.Kind == ChamberKind.Anomaly);
                if (room == null) continue;
                seen |= 1 << (int)room.Anomaly;
                var props = ChamberDresser.Plan(region).Props.Where(p => p.Chamber == room.Index).ToArray();
                if (room.Anomaly == AnomalyKind.Untouched)
                {
                    Assert.That(props.Length, Is.EqualTo(6));
                    Assert.That(props.All(p => p.Lit && p.Kind == PropKind.WallTorch), Is.True);
                    Assert.That(region.Water?.IsFloodedNode(room.X, room.Y) ?? false, Is.False);
                    continue;
                }

                bool mirror = room.Anomaly == AnomalyKind.Mirrored;
                Assert.That(room.Nodes.size, Is.EqualTo(home.StartChamber.Nodes.size));
                Assert.That(room.WakeNode.Value.x, Is.EqualTo(room.Doors[0].InsideNode.x));
                if (!mirror)
                {
                    Assert.That(props.Length, Is.EqualTo(original.Length));
                    Assert.That(room.WakeNode.Value - room.Nodes.min, Is.EqualTo(home.StartNode - home.StartChamber.Nodes.min));
                }
                for (int n = 0; n < original.Length; n++)
                {
                    Vector3 offset = original[n].Position - home.StartChamber.WorldCenter;
                    if (mirror) offset.x = -offset.x;
                    Assert.That(props[n].Kind, Is.EqualTo(original[n].Kind));
                    Assert.That(props[n].Seed, Is.EqualTo(original[n].Seed));
                    Assert.That(Vector3.Distance(props[n].Position, room.WorldCenter + offset), Is.LessThan(0.001f));
                }
                if (!mirror) continue;
                var door = new ChamberLayout(region, room).Doors[0].Edge;
                Assert.That(props.Any(p => p.Kind == PropKind.Statue), Is.True);
                Assert.That(props.Any(p => p.Kind == PropKind.Skull), Is.True);
                foreach (var prop in props.Where(p => p.Kind == PropKind.Statue || p.Kind == PropKind.Skull))
                {
                    Vector3 toward = new Vector3(door.x, prop.Position.y, door.y) - prop.Position;
                    Assert.That(Vector3.Dot(prop.Rotation * Vector3.forward, toward.normalized), Is.GreaterThan(0.999f));
                }
            }
            Assert.That(seen, Is.EqualTo(14));
        }

        [Test]
        public void EntryAndExitFadeWithoutStartingAnEpisode()
        {
            int crossings = 0;
            void Count(bool inside) => crossings++;
            AnomalyPresence.Changed += Count;
            try
            {
                float initial = Dread.Value;
                bool episode = Dread.EpisodeActive;
                AnomalyPresence.Step(true, 0.3f);
                Assert.That(AnomalyPresence.AmbienceGain, Is.InRange(0.2f, 0.9f));
                AnomalyPresence.Step(true, 1f);
                Assert.That(AnomalyPresence.AmbienceGain, Is.EqualTo(0.12f).Within(0.001f));
                Assert.That(Dread.Value, Is.EqualTo(Mathf.Max(initial, 0.2f)));
                Assert.That(Dread.EpisodeActive, Is.EqualTo(episode));
                AnomalyPresence.Step(false, 2f);
                Assert.That(Dread.Value, Is.EqualTo(initial));
                Assert.That(AnomalyPresence.AmbienceGain, Is.EqualTo(1f));
                Assert.That(crossings, Is.EqualTo(2));
            }
            finally
            {
                AnomalyPresence.Changed -= Count;
                AnomalyPresence.Step(false, 2f);
            }
        }

        [Test]
        public void ShiftCanRemoveOrMoveTheRoomWhileReplayIsStable()
        {
            var gone = new Vector2Int(14, 16);
            var moved = new Vector2Int(15, 16);
            Chamber Find(Vector2Int id, int version) => RegionGenerator.Generate(42, id, version)
                .Chambers.SingleOrDefault(c => c.Kind == ChamberKind.Anomaly);
            Assert.That(Find(gone, 0).Anomaly, Is.EqualTo(AnomalyKind.Mirrored));
            Assert.That(Find(gone, 1), Is.Null);
            Chamber first = Find(moved, 0);
            Chamber shifted = Find(moved, 1);
            Assert.That(shifted.Nodes, Is.Not.EqualTo(first.Nodes));
            Assert.That(Find(moved, 1).Nodes, Is.EqualTo(shifted.Nodes));
            Assert.That(Find(moved, 1).Anomaly, Is.EqualTo(shifted.Anomaly));
            Assert.That(Find(moved, 0).Nodes, Is.EqualTo(first.Nodes));
        }

        [Test]
        public void PreviewIsOptInAndLeavesNormalHomeUntouched()
        {
            var settings = new RegionSettings { PreviewAnomalies = true };
            var home = RegionGenerator.Generate(42, settings);
            var variants = home.Chambers.Where(c => c.Kind == ChamberKind.Anomaly).Select(c => c.Anomaly);
            Assert.That(variants, Is.EquivalentTo(new[] { AnomalyKind.Twin, AnomalyKind.Untouched, AnomalyKind.Mirrored }));
            Assert.That(RegionGenerator.Generate(42).Chambers.Any(c => c.Kind == ChamberKind.Anomaly), Is.False);
            Assert.That(settings.PreviewAnomalies, Is.True);
        }

        [Test]
        public void RareAndOptional()
        {
            int count = 0;
            for (int i = 0; i < 100; i++)
            {
                var region = RegionGenerator.Generate(42, new Vector2Int(i, 16));
                var room = region.Chambers.SingleOrDefault(c => c.Kind == ChamberKind.Anomaly);
                if (room == null) continue;
                count++;
                Assert.That(room.Doors.Count, Is.EqualTo(1));
                Assert.That(region.MainRoute.Any(room.Contains), Is.False);
                Assert.That(region.GetPathSteps(room.X, room.Y), Is.Positive);
                Assert.That(region.EnemySpawnNodes.Any(room.Contains), Is.False);
                Assert.That(region.Hideouts.Any(room.Contains), Is.False);
                Assert.That(region.LootNodes.Any(room.Contains), Is.False);
                Assert.That(region.DeadEnds.Any(room.Contains), Is.False);
                Assert.That(region.GetChamberIndex(room.X, room.Y), Is.EqualTo(room.Index));
            }
            Assert.That(count, Is.InRange(18, 42));
        }
    }
}
