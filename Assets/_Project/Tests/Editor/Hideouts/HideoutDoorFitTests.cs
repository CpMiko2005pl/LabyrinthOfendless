using LabyrinthOfEndless.Hideouts;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Hideouts
{
    public sealed class HideoutDoorFitTests
    {
        private const float Width = 1.3f;
        private const float Height = 2.4f;
        private const float HalfWall = 1f;

        // The leaf of hideout_door.fbx as Unity imports it: from the hinge toward -X.
        private static readonly Bounds Leaf = new Bounds(new Vector3(-0.64f, 1.16f, -0.002f), new Vector3(1.18f, 2.3f, 0.05f));

        [Test]
        public void ClosedLeaf_FillsTheOpening()
        {
            Vector3 left = HideoutDoorFit.LeafPoint(Width, Height, Leaf, new Vector3(Leaf.min.x, Leaf.min.y, 0f), 0f);
            Vector3 right = HideoutDoorFit.LeafPoint(Width, Height, Leaf, new Vector3(Leaf.max.x, Leaf.max.y, 0f), 0f);
            Assert.That(left.x, Is.EqualTo(-Width * 0.5f + HideoutDoorFit.SideGap).Within(0.001f));
            Assert.That(right.x, Is.EqualTo(Width * 0.5f - HideoutDoorFit.SideGap).Within(0.001f));
            Assert.That(left.y, Is.EqualTo(HideoutDoorFit.BottomGap).Within(0.001f));
            Assert.That(right.y, Is.EqualTo(Height - HideoutDoorFit.TopGap).Within(0.001f));
            Assert.That(left.z, Is.EqualTo(HideoutDoorFit.LeafDepth).Within(0.001f));
        }

        [Test]
        public void Swing_StaysInsideTheJambsAndTheWall_AndOpensIntoTheRoom()
        {
            for (int step = 0; step <= 40; step++)
            {
                float amount = step / 40f;
                for (int corner = 0; corner < 4; corner++)
                {
                    var mesh = new Vector3(corner % 2 == 0 ? Leaf.min.x : Leaf.max.x, 1f, corner < 2 ? Leaf.min.z : Leaf.max.z);
                    Vector3 point = HideoutDoorFit.LeafPoint(Width, Height, Leaf, mesh, amount);
                    Assert.That(Mathf.Abs(point.x), Is.LessThan(Width * 0.5f), $"corner {corner} at {amount:F2} cuts a jamb: {point:F3}");
                    Assert.That(Mathf.Abs(point.z), Is.LessThan(HalfWall), $"corner {corner} at {amount:F2} leaves the wall: {point:F3}");
                }
            }

            Vector3 tip = HideoutDoorFit.LeafPoint(Width, Height, Leaf, new Vector3(Leaf.min.x, 1f, 0f), 1f);
            Assert.That(tip.z, Is.LessThan(HideoutDoorFit.LeafDepth - 1f), "open, the leaf points into the room (-Z)");
        }

        [Test]
        public void LookingThroughTheDoorway_TargetsTheDoor_FromBothSides()
        {
            var eyeOutside = new Vector3(0.2f, 1.6f, 1.6f);
            Assert.That(HideoutDoorFit.AimsAtOpening(eyeOutside, Vector3.back, Width, Height, 2.4f, out float d), Is.True);
            Assert.That(d, Is.EqualTo(1.6f - HideoutDoorFit.LeafDepth).Within(0.001f));
            var eyeInside = new Vector3(0f, 1.6f, -1.5f);
            Assert.That(HideoutDoorFit.AimsAtOpening(eyeInside, Vector3.forward, Width, Height, 2.4f, out _), Is.True);
            // Looking away, past the jamb, or from too far does not.
            Assert.That(HideoutDoorFit.AimsAtOpening(eyeInside, Vector3.back, Width, Height, 2.4f, out _), Is.False);
            Assert.That(HideoutDoorFit.AimsAtOpening(new Vector3(1.2f, 1.6f, 1.6f), Vector3.back, Width, Height, 2.4f, out _), Is.False);
            Assert.That(HideoutDoorFit.AimsAtOpening(new Vector3(0f, 1.6f, 4f), Vector3.back, Width, Height, 2.4f, out _), Is.False);
        }
    }
}
