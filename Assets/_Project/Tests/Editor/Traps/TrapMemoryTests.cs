using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Traps
{
    public sealed class TrapMemoryTests
    {
        private static TrapSite Site(int x)
        {
            var node = new Vector2Int(x, 3);
            return new TrapSite(TrapSites.MakeId(new Vector2Int(0, 2), node, MazeDirection.East, 64), new Vector2Int(0, 2),
                node, MazeDirection.East, 3);
        }

        [SetUp]
        [TearDown]
        public void Clean()
        {
            TrapMemory.Reset();
        }

        [Test]
        public void TakingAHuntersLineRemembersItAndCarriesIt()
        {
            TrapSite site = Site(4);
            Assert.IsTrue(TrapMemory.TryTake(site, TrapOwner.Hunters));
            Assert.IsTrue(TrapMemory.IsRemoved(site.Id));
            Assert.AreEqual(1, TrapMemory.Carried);
        }

        [Test]
        public void ThePlayerCarriesAtMostThree()
        {
            for (int i = 0; i < TrapMemory.MaxCarried; i++)
            {
                Assert.IsTrue(TrapMemory.TryTake(Site(i), TrapOwner.Hunters));
            }

            Assert.IsFalse(TrapMemory.TryTake(Site(9), TrapOwner.Hunters));
            Assert.IsFalse(TrapMemory.IsRemoved(Site(9).Id), "a line that could not be carried stays");
            Assert.AreEqual(TrapMemory.MaxCarried, TrapMemory.Carried);
        }

        [Test]
        public void SettingUsesACarriedLineAndTakingItBackReturnsIt()
        {
            Assert.IsFalse(TrapMemory.TrySet(Site(1)), "nothing to set");
            TrapMemory.TryTake(Site(1), TrapOwner.Hunters);
            Assert.IsTrue(TrapMemory.TrySet(Site(5)));
            Assert.AreEqual(0, TrapMemory.Carried);
            Assert.IsTrue(TrapMemory.IsPlaced(Site(5).Id));
            Assert.IsTrue(TrapMemory.TryTake(Site(5), TrapOwner.Player));
            Assert.IsFalse(TrapMemory.IsPlaced(Site(5).Id));
            Assert.AreEqual(1, TrapMemory.Carried);
        }

        [Test]
        public void ResetForgetsTheRun()
        {
            TrapMemory.TryTake(Site(2), TrapOwner.Hunters);
            TrapMemory.TrySet(Site(6));
            TrapMemory.Reset();
            Assert.AreEqual(0, TrapMemory.Carried);
            Assert.IsFalse(TrapMemory.IsRemoved(Site(2).Id));
            Assert.AreEqual(0, TrapMemory.Placed.Count);
        }
    }
}
