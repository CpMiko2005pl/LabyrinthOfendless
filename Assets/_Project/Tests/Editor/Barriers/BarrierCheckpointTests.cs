using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers.Tests
{
    public class BarrierCheckpointTests
    {
        [Test]
        public void OnlyMatchingCheckpointRestoresCollapseAndClosingSide()
        {
            var state = new GateState();
            state.Close(-2);
            var gates = new Dictionary<long, GateState> { [long.MinValue] = state, [2] = new GateState() };
            var fallen = new HashSet<long> { long.MaxValue };
            string json = JsonUtility.ToJson(BarrierCheckpoint.Capture(123, 789, fallen, gates));
            gates.Clear();
            fallen.Clear();
            var data = JsonUtility.FromJson<BarrierCheckpoint>(json);
            Assert.IsFalse(data.Apply(321, 789, fallen, gates));
            Assert.IsFalse(data.Apply(123, 888, fallen, gates));
            Assert.IsEmpty(fallen);
            Assert.IsEmpty(gates);
            Assert.IsTrue(data.Apply(123, 789, fallen, gates));
            Assert.That(gates.Count, Is.EqualTo(1));
            Assert.IsTrue(gates[long.MinValue].CanLift(-1));
            Assert.IsTrue(fallen.Contains(long.MaxValue));
        }
    }
}
