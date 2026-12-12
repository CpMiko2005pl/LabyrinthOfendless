using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Vignettes;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Vignettes
{
    public sealed class GateMemoryTests
    {
        private const int Seed = 777;
        private static readonly Vector2Int Home = Vector2Int.zero;
        private static readonly Vector2Int First = new Vector2Int(0, 1);
        private static readonly Vector2Int Second = new Vector2Int(0, 2);

        private string _path;

        [SetUp]
        public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "gates_test_" + System.Guid.NewGuid().ToString("N") + ".json");
            GateMemory.Path = _path;
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_path))
            {
                File.Delete(_path);
            }

            if (File.Exists(_path + ".tmp"))
            {
                File.Delete(_path + ".tmp");
            }

            GateMemory.Path = null;
        }

        [Test]
        public void AnAttemptCountsAtItsFarthestGateOnly()
        {
            var ledger = new GateLedger();
            ledger.Begin(Seed, 1);
            Assert.That(ledger.Reach(Home, First, 1), Is.True);
            Assert.That(ledger.Reach(First, Second, 2), Is.True);
            Assert.That(ledger.Reach(First, new Vector2Int(1, 1), 1), Is.False, "a gate to the side does not lead on");
            Assert.That(ledger.Reach(Home, First, 1), Is.False, "back through an earlier gate is not farther");

            ledger.Begin(Seed, 2);
            Assert.That(ledger.CountAt(Seed, First, Second), Is.EqualTo(1));
            Assert.That(ledger.CountAt(Seed, Home, First), Is.EqualTo(0), "the first attempt got farther than this gate");
        }

        [Test]
        public void AJumpOnToTheSavedSpot_IsNoGate_AndAContinuedAttemptCountsOnce()
        {
            var ledger = new GateLedger();
            ledger.Begin(Seed, 30);
            Assert.That(ledger.Reach(Home, new Vector2Int(2, 5), 5), Is.False, "(0,0) to the saved region after Kontynuuj");
            Assert.That(ledger.Reach(Home, Second, 2), Is.False, "two regions at once is no gate either");
            Assert.That(GateLedger.IsGate(First, Second), Is.True);

            Assert.That(ledger.Reach(Home, First, 1), Is.True);
            Assert.That(ledger.Reach(First, Second, 2), Is.True);

            // Quit to the menu and "Kontynuuj": the same attempt goes on.
            ledger.Begin(Seed, 30);
            Assert.That(ledger.Reach(First, Second, 2), Is.False, "already this far");
            Assert.That(ledger.Attempts.Count, Is.EqualTo(1), "one attempt, not two");

            ledger.Begin(Seed, 31);
            Assert.That(ledger.CountAt(Seed, First, Second), Is.EqualTo(1));
        }

        [Test]
        public void TheAttemptBeingPlayedIsNotCounted()
        {
            var ledger = new GateLedger();
            ledger.Begin(Seed, 1);
            ledger.Reach(Home, First, 1);
            Assert.That(ledger.CountAt(Seed, Home, First), Is.EqualTo(0));

            ledger.Begin(Seed, 2);
            ledger.Reach(Home, First, 1);
            Assert.That(ledger.CountAt(Seed, Home, First), Is.EqualTo(1));

            ledger.Begin(Seed, 3);
            Assert.That(ledger.CountAt(Seed, Home, First), Is.EqualTo(2), "a stroke for each earlier attempt");
            Assert.That(ledger.CountAt(Seed + 1, Home, First), Is.EqualTo(0), "another world remembers nothing of it");
        }

        [Test]
        public void TheLedgerIsSwappedIn_AndAWholeTemporaryFileIsReadWhenTheMainIsGone()
        {
            GateMemory.Ledger.Begin(Seed, 20);
            GateMemory.Ledger.Reach(Home, First, 1);
            GateMemory.Save();
            GateMemory.Ledger.Reach(First, Second, 2);
            GateMemory.Save();
            Assert.That(File.Exists(_path + ".tmp"), Is.False, "the temporary file is swapped in, not left behind");

            // A crash after the old file went and before the new one came.
            File.Move(_path, _path + ".tmp");
            GateMemory.Path = _path;
            GateMemory.Ledger.Begin(Seed, 21);
            Assert.That(GateMemory.Ledger.CountAt(Seed, First, Second), Is.EqualTo(1));
        }

        [Test]
        public void TheFileKeepsTheLedgerApartFromTheSave()
        {
            GateMemory.Ledger.Begin(Seed, 10);
            GateMemory.Ledger.Reach(Home, First, 1);
            GateMemory.Save();
            Assert.That(File.Exists(_path), Is.True);

            GateMemory.Path = _path;
            GateMemory.Ledger.Begin(Seed, 11);
            Assert.That(GateMemory.Ledger.CountAt(Seed, Home, First), Is.EqualTo(1));
        }

        [Test]
        public void ABrokenFileStartsEmpty()
        {
            File.WriteAllText(_path, "{ not json");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            GateMemory.Path = _path;
            Assert.That(GateMemory.Ledger.Attempts.Count, Is.EqualTo(0));
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
        }

        [Test]
        public void OldAttemptsAreForgottenFirst()
        {
            var ledger = new GateLedger();
            for (int i = 0; i < GateLedger.MaxAttempts + 10; i++)
            {
                ledger.Begin(Seed, i + 1);
                ledger.Reach(Home, First, 1);
            }

            Assert.That(ledger.Attempts.Count, Is.EqualTo(GateLedger.MaxAttempts));
            Assert.That(ledger.Attempts[0].Id, Is.EqualTo(11));
        }

        [Test]
        public void StonesStandAtTheRememberedGates()
        {
            RegionData region = RegionGenerator.Generate(Seed, First);
            var ledger = new GateLedger();
            ledger.Begin(Seed, 1);
            ledger.Reach(First, Second, 2);
            ledger.Begin(Seed, 2);
            ledger.Reach(Home, First, 1);
            ledger.Begin(Seed, 3);
            ledger.Reach(First, Second, 2);
            ledger.Begin(Seed, 4);

            var stones = new List<GateStone>();
            GateStones.Pick(region, ledger, stones);
            Assert.That(stones.Count, Is.EqualTo(1));
            GateStone stone = stones[0];
            Assert.That(stone.Side, Is.EqualTo(MazeDirection.North));
            Assert.That(stone.Count, Is.EqualTo(2));
            Assert.That(stone.Node, Is.EqualTo(region.GetGateNode(MazeDirection.North)));

            // On the floor of the gate's node, beside the way through, short of the boundary.
            Vector3 centre = region.GetNodeCenter(stone.Node);
            Vector3 position = stone.Position(region);
            Assert.That(Mathf.Abs(position.x - centre.x), Is.InRange(1f, MazeMetrics.CellSize * 0.5f - 0.3f));
            Assert.That(position.z - centre.z, Is.InRange(0.5f, MazeMetrics.CellSize * 0.5f - 0.3f));

            GateStones.Pick(RegionGenerator.Generate(Seed, Home), ledger, stones);
            Assert.That(stones.Count, Is.EqualTo(1), "the home region remembers the attempt that ended at its gate");
            Assert.That(stones[0].Count, Is.EqualTo(1));
        }
    }
}
