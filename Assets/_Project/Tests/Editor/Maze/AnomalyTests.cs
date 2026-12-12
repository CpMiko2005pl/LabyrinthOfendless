using System.Linq;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Maze
{
    public sealed class AnomalyTests
    {
        // Captured from the generator before anomalies, including the last shallow row.
        [TestCase(0, 17758007174888191709UL)]
        [TestCase(1, 5567983515827087516UL)]
        [TestCase(7, 2840485117318275503UL)]
        [TestCase(15, 4417658792739315313UL)]
        public void ShallowLayoutsAreUnchanged(int row, ulong checksum)
        {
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
            }
            Assert.That(count, Is.InRange(18, 42));
        }
    }
}
