using System.Linq;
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
