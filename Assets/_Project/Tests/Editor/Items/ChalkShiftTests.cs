using System.Collections.Generic;
using LabyrinthOfEndless.Items;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Items
{
    /// <summary>The Shift rebuilds a region: the marks drawn on its old walls go, the others stay.</summary>
    public sealed class ChalkShiftTests
    {
        private static ChalkMark Mark(float x, byte shape)
        {
            return new ChalkMark { Position = new Vector3(x, 1.4f, 3f), Normal = Vector3.back, Along = Vector3.up, Shape = shape, Size = 0.4f, Seed = x };
        }

        [Test]
        public void ARegionAtVersions0And1_SharesNoChalkMarks()
        {
            var marks = new ChalkMarks();
            marks.UseWorld(1977);
            var rebuilt = new Vector2Int(0, 0);
            var kept = new Vector2Int(0, 3);
            marks.Add(rebuilt, Mark(1f, 0));
            marks.Add(kept, Mark(2f, 1));
            marks.Add(rebuilt, Mark(3f, 2));
            marks.Add(kept, Mark(4f, 3));
            var changed = new List<Vector2Int>();
            marks.Changed += changed.Add;

            int gone = ChalkShift.Forget(marks, new[] { rebuilt, new Vector2Int(5, 5) });

            Assert.That(gone, Is.EqualTo(2));
            Assert.That(marks.In(rebuilt), Is.Empty, "the marks of the old walls are gone");
            Assert.That(marks.In(kept).Count, Is.EqualTo(2));
            Assert.That(marks.In(kept)[0].Seed, Is.EqualTo(2f), "the others keep their order");
            Assert.That(marks.In(kept)[1].Shape, Is.EqualTo(3));
            Assert.That(marks.Count, Is.EqualTo(2));
            Assert.That(marks.Seed, Is.EqualTo(1977));
            Assert.That(changed, Is.EqualTo(new[] { rebuilt }), "only the rebuilt region is redrawn, once");

            changed.Clear();
            Assert.That(ChalkShift.Forget(marks, new[] { new Vector2Int(9, 9) }), Is.Zero);
            Assert.That(changed, Is.Empty, "nothing to wipe, nothing redrawn");
        }
    }
}
