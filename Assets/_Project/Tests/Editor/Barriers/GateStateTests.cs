using NUnit.Framework;

namespace LabyrinthOfEndless.Barriers.Tests
{
    public class GateStateTests
    {
        [Test]
        public void MustReleaseThenHoldFromClosingSide()
        {
            var gate = new GateState();
            Assert.IsFalse(gate.Close(0));
            Assert.IsTrue(gate.Close(-1));
            Assert.IsFalse(gate.Close(1));
            Assert.IsFalse(gate.Tick(4, -1, true, false));
            gate.Tick(1, -1, false, false);
            Assert.IsFalse(gate.Tick(4, 1, true, false));
            Assert.IsFalse(gate.Tick(2, -1, true, false));
            gate.Tick(0.1f, 0, false, false);
            Assert.IsFalse(gate.Tick(1, -1, true, false));
            Assert.IsTrue(gate.Tick(1.5f, -1, true, false));
            Assert.IsFalse(gate.Closed);
        }

        [Test]
        public void OnlyContinuousHunterPresenceOpensGate()
        {
            var gate = new GateState();
            gate.Close(1);
            Assert.IsFalse(gate.Tick(60, 0, false, false));
            Assert.IsFalse(gate.Tick(19, 0, false, true));
            gate.Tick(1, 0, false, false);
            Assert.IsFalse(gate.Tick(19, 0, false, true));
            Assert.IsTrue(gate.Tick(1, 0, false, true));
        }
    }
}
