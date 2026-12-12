using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Traps
{
    public class TrapShiftTests
    {
        private const int Seed = 1977;

        [TearDown]
        public void TearDown()
        {
            TrapMemory.Reset();
        }

        [Test]
        public void RegionInVersionZeroAndOne_DoNotShareLines()
        {
            var coordinates = new Vector2Int(1, 2);
            RegionBundle old = RegionBundle.Generate(Seed, coordinates, 0, new RegionSettings());
            RegionBundle rebuilt = RegionBundle.Generate(Seed, coordinates, 1, new RegionSettings());
            TrapSite before = TrapSites.Make(old.Region, new Vector2Int(3, 3), MazeDirection.East, 2);
            TrapSite after = TrapSites.Make(rebuilt.Region, new Vector2Int(3, 3), MazeDirection.East, 2);
            Assert.AreNotEqual(before.Id, after.Id);

            // A line taken down in the old layout is not taken down in the new one.
            Assert.IsTrue(TrapMemory.TryTake(before, TrapOwner.Hunters));
            Assert.IsTrue(TrapMemory.IsRemoved(before.Id));
            Assert.IsFalse(TrapMemory.IsRemoved(after.Id));
        }

        [Test]
        public void VersionZero_KeepsTheOldIds()
        {
            var coordinates = new Vector2Int(0, 1);
            RegionBundle bundle = RegionBundle.Generate(Seed, coordinates, 0, new RegionSettings());
            TrapSite site = TrapSites.Make(bundle.Region, new Vector2Int(2, 4), MazeDirection.North, 1);
            Assert.AreEqual(TrapSites.MakeId(coordinates, new Vector2Int(2, 4), MazeDirection.North, bundle.Region.NodesX), site.Id);
        }

        [Test]
        public void LinesSetInARebuiltRegion_AreLost_OthersStay()
        {
            RegionBundle near = RegionBundle.Generate(Seed, new Vector2Int(0, 0), 0, new RegionSettings());
            RegionBundle far = RegionBundle.Generate(Seed, new Vector2Int(0, 3), 0, new RegionSettings());
            TrapSite kept = TrapSites.Make(near.Region, new Vector2Int(1, 1), MazeDirection.East, 0);
            TrapSite lost = TrapSites.Make(far.Region, new Vector2Int(1, 1), MazeDirection.East, 0);
            for (int i = 0; i < 2; i++)
            {
                TrapSite hunters = TrapSites.Make(near.Region, new Vector2Int(5, 5 + i), MazeDirection.East, 2);
                Assert.IsTrue(TrapMemory.TryTake(hunters, TrapOwner.Hunters));
            }

            Assert.IsTrue(TrapMemory.TrySet(kept));
            Assert.IsTrue(TrapMemory.TrySet(lost));
            Assert.AreEqual(1, TrapMemory.ForgetRegions(new List<Vector2Int> { new Vector2Int(0, 3) }));
            Assert.IsTrue(TrapMemory.IsPlaced(kept.Id));
            Assert.IsFalse(TrapMemory.IsPlaced(lost.Id));
            Assert.AreEqual(0, TrapMemory.Carried);
        }
    }
}
