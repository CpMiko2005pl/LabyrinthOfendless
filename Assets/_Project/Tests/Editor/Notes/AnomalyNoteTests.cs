using System.Linq;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Notes;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Notes
{
    public sealed class AnomalyNoteTests
    {
        [TestCase(5)]
        [TestCase(14)]
        [TestCase(15)]
        public void ARepeatedBedrollOrSkullNeverAttractsANote(int column)
        {
            var bundle = RegionBundle.Generate(42, new Vector2Int(column, 16), null);
            var room = bundle.Region.Chambers.Single(c => c.Kind == ChamberKind.Anomaly);
            foreach (var site in NoteSites.Plan(bundle))
            foreach (Vector3 point in site.Candidates)
            {
                bool inside = point.x >= room.WorldMin.x && point.x <= room.WorldMax.x
                    && point.z >= room.WorldMin.z && point.z <= room.WorldMax.z;
                Assert.That(inside, Is.False);
            }
        }
    }
}
