using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace LabyrinthOfEndless.Barriers.Tests
{
    public class PassageGateTests
    {
        [Test]
        public void ImportedGateStartsClearAndRestoresCarving()
        {
            var model = Object.Instantiate(Resources.Load<GameObject>("Barriers/Gate"));
            try
            {
                var kit = Resources.Load<BarrierKit>("Barriers/Kit");
                var gate = model.AddComponent<PassageGate>();
                var state = new GateState();
                gate.Setup(state, kit);
                Assert.IsFalse(gate.GetComponent<BoxCollider>().enabled);
                Assert.IsFalse(gate.GetComponent<NavMeshObstacle>().enabled);
                var grate = model.transform.Find("Grate").GetComponent<Renderer>();
                Assert.That(grate.bounds.min.y, Is.EqualTo(2.6f).Within(.12f));
                Assert.That(grate.bounds.size.x, Is.EqualTo(3.86f).Within(.2f));
                Assert.That(grate.sharedMaterial.name, Is.EqualTo("M_Prop_rusty_iron"));
                Assert.That(model.transform.Find("Frame").GetComponent<Renderer>().sharedMaterials,
                    Has.Some.Property("name").EqualTo("M_Prop_wet_wood"));
                Assert.IsNotNull(kit.Sound("gate_slam_01"));
                Assert.IsTrue(gate.Close(1));
                Assert.IsTrue(gate.GetComponent<BoxCollider>().enabled);
                var cut = gate.GetComponent<NavMeshObstacle>();
                Assert.IsTrue(cut.enabled && cut.carving);
                gate.Advance(1, 0, false);
                gate.Advance(.1f, 1, false);
                gate.Advance(3, 1, true);
                Assert.IsFalse(cut.enabled);
            }
            finally { Object.DestroyImmediate(model); }
        }
    }
}
