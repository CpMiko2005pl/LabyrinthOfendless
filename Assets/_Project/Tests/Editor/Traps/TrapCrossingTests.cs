using LabyrinthOfEndless.Traps;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Traps
{
    public sealed class TrapCrossingTests
    {
        private static readonly Vector3 A = new Vector3(-2f, 0f, 0f);
        private static readonly Vector3 B = new Vector3(2f, 0f, 0f);

        [Test]
        public void WalkingThroughTheLineCrossesIt()
        {
            Assert.IsTrue(TrapCrossing.Crossed(new Vector3(0.5f, 0f, -0.1f), new Vector3(0.6f, 0f, 0.1f), A, B));
            Assert.IsTrue(TrapCrossing.Crossed(new Vector3(-1.9f, 0f, 0.2f), new Vector3(-1.9f, 0f, -0.05f), A, B));
        }

        [Test]
        public void WalkingBesideOrPastTheEndsDoesNot()
        {
            Assert.IsFalse(TrapCrossing.Crossed(new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, -0.2f), A, B), "stops short");
            Assert.IsFalse(TrapCrossing.Crossed(new Vector3(2.3f, 0f, -0.5f), new Vector3(2.3f, 0f, 0.5f), A, B), "past the end");
            Assert.IsFalse(TrapCrossing.Crossed(new Vector3(-1f, 0f, 0.3f), new Vector3(1f, 0f, 0.3f), A, B), "along it");
            Assert.IsFalse(TrapCrossing.Crossed(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f), A, B), "standing");
        }

        [Test]
        public void StandingOnTheLineAndLeavingCountsOnce()
        {
            // Ends exactly on the line: counts; starts on it and walks away: does not count again.
            Assert.IsTrue(TrapCrossing.Crossed(new Vector3(0f, 0f, -0.2f), new Vector3(0f, 0f, 0f), A, B));
            Assert.IsFalse(TrapCrossing.Crossed(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0.2f), A, B));
        }

        [Test]
        public void AJumpClearsTheLine()
        {
            Assert.IsTrue(TrapCrossing.LowEnough(0.02f, 0f));
            Assert.IsTrue(TrapCrossing.LowEnough(-0.3f, -0.3f), "in water the floor is lower");
            Assert.IsFalse(TrapCrossing.LowEnough(0.45f, 0f));
        }

        [Test]
        public void OnlyASlowCrouchIsCareful()
        {
            Assert.IsTrue(TrapCrossing.Careful(true, 1.8f, 1.8f));
            Assert.IsTrue(TrapCrossing.Careful(true, 0f, 1.8f));
            Assert.IsFalse(TrapCrossing.Careful(false, 0.5f, 1.8f), "walking upright");
            Assert.IsFalse(TrapCrossing.Careful(true, 3.5f, 1.8f), "sliding into a crouch at speed");
        }

        [Test]
        public void HuntersKnowTheirLinesAndThePlayerKnowsTheirs()
        {
            Assert.IsTrue(TrapCrossing.Trips(TrapOwner.Hunters, true, false), "player on a hunters' line");
            Assert.IsTrue(TrapCrossing.Trips(TrapOwner.Hunters, false, false), "a Lost on a hunters' line");
            Assert.IsFalse(TrapCrossing.Trips(TrapOwner.Hunters, false, true), "a hunter on their own line");
            Assert.IsFalse(TrapCrossing.Trips(TrapOwner.Player, true, false), "player on their own line");
            Assert.IsTrue(TrapCrossing.Trips(TrapOwner.Player, false, true), "a hunter on the player's line");
            Assert.IsTrue(TrapCrossing.Trips(TrapOwner.Player, false, false), "a Lost on the player's line");
        }
    }
}
