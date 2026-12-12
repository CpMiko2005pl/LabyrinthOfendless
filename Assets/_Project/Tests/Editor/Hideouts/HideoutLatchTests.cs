using LabyrinthOfEndless.Hideouts;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Hideouts
{
    public sealed class HideoutLatchTests
    {
        [Test]
        public void Tap_OpensAndCloses_AndDoesNotLiftTheBar()
        {
            Assert.That(HideoutLatch.Tap(HideoutDoorState.Closed), Is.EqualTo(HideoutDoorState.Open));
            Assert.That(HideoutLatch.Tap(HideoutDoorState.Open), Is.EqualTo(HideoutDoorState.Closed));
            Assert.That(HideoutLatch.Tap(HideoutDoorState.Barred), Is.EqualTo(HideoutDoorState.Barred));
        }

        [Test]
        public void Hold_BarsAClosedOrOpenDoor_AndLiftsTheBar()
        {
            Assert.That(HideoutLatch.Hold(HideoutDoorState.Closed), Is.EqualTo(HideoutDoorState.Barred));
            Assert.That(HideoutLatch.Hold(HideoutDoorState.Open), Is.EqualTo(HideoutDoorState.Barred));
            Assert.That(HideoutLatch.Hold(HideoutDoorState.Barred), Is.EqualTo(HideoutDoorState.Closed));
        }

        [Test]
        public void OnlyAnOpenDoor_LetsAnyoneThrough()
        {
            Assert.That(HideoutLatch.BlocksPassage(HideoutDoorState.Closed), Is.True);
            Assert.That(HideoutLatch.BlocksPassage(HideoutDoorState.Barred), Is.True);
            Assert.That(HideoutLatch.BlocksPassage(HideoutDoorState.Open), Is.False);
        }

        [Test]
        public void OnlyABarredDoor_CutsTheNavMesh()
        {
            Assert.That(HideoutLatch.CutsNavMesh(HideoutDoorState.Barred), Is.True);
            Assert.That(HideoutLatch.CutsNavMesh(HideoutDoorState.Closed), Is.False);
            Assert.That(HideoutLatch.CutsNavMesh(HideoutDoorState.Open), Is.False);
        }

        [Test]
        public void E_CountsOnlyWhenPlaying()
        {
            Assert.That(HideoutInput.Allowed(true, true, false, 1f, false), Is.True);
            Assert.That(HideoutInput.Allowed(true, true, false, 0f, false), Is.False, "pause menu");
            Assert.That(HideoutInput.Allowed(true, true, false, 1f, true), Is.False, "note or journal open, or closing this frame");
            Assert.That(HideoutInput.Allowed(true, true, true, 1f, false), Is.False, "dead");
            Assert.That(HideoutInput.Allowed(true, false, false, 1f, false), Is.False, "control taken away");
            Assert.That(HideoutInput.Allowed(false, false, true, 1f, false), Is.False, "no player");
        }

        [Test]
        public void Rest_IsOnlyInsideTheRoom()
        {
            Vector3 door = Vector3.zero;
            Vector3 outward = Vector3.forward;
            Assert.That(HideoutRestRules.IsInside(door, outward, new Vector3(0f, 0f, -2f)), Is.True);
            Assert.That(HideoutRestRules.IsInside(door, outward, new Vector3(0f, 0f, 2f)), Is.False);
            Assert.That(HideoutRestRules.IsInside(door, outward, new Vector3(0f, 0f, -8f)), Is.False);
            // The back corners of the 4 x 4 m room count; the corridor beside the wall does not.
            Assert.That(HideoutRestRules.IsInside(door, outward, new Vector3(1.9f, 0f, -4.9f)), Is.True);
            Assert.That(HideoutRestRules.IsInside(door, outward, new Vector3(-1.9f, 0f, -4.9f)), Is.True);
            Assert.That(HideoutRestRules.IsInside(door, outward, new Vector3(4.5f, 0f, -3f)), Is.False);
            // Standing in the doorway is not inside yet.
            Assert.That(HideoutRestRules.IsInside(door, outward, new Vector3(0f, 0f, 0.1f)), Is.False);
        }
    }
}
