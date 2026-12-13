using LabyrinthOfEndless.Hideouts;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Hideouts
{
    public sealed class HideoutRestGateTests
    {
        private const float Step = 0.1f;

        private static int HoldFor(HideoutRestGate gate, long room, float seconds, bool freshPress = true)
        {
            int rests = 0;
            for (float t = 0f; t < seconds; t += Step)
            {
                if (gate.Tick(room, true, freshPress && t == 0f, true, Step))
                {
                    rests++;
                }
            }

            return rests;
        }

        [Test]
        public void HoldingE_RestsOnce_EvenWhenKeptDown()
        {
            var gate = new HideoutRestGate();
            Assert.That(HoldFor(gate, 5, 10f), Is.EqualTo(1));
        }

        [Test]
        public void ASecondRest_NeedsLeavingTheRoom()
        {
            var gate = new HideoutRestGate();
            Assert.That(HoldFor(gate, 5, 2f), Is.EqualTo(1));
            gate.Tick(5, true, false, false, Step);
            Assert.That(HoldFor(gate, 5, 2f), Is.Zero, "same visit");
            gate.Tick(0, false, false, false, Step);
            Assert.That(HoldFor(gate, 5, 2f), Is.EqualTo(1), "after stepping out and back in");
        }

        [Test]
        public void AHoldStartedElsewhere_DoesNotRest()
        {
            // E pressed to bar the door (looking at it), then the player turns away still holding.
            var gate = new HideoutRestGate();
            gate.Tick(5, false, true, true, Step);
            Assert.That(HoldFor(gate, 5, 3f, false), Is.Zero);
        }

        [Test]
        public void ARestGivenBackAfterAFailedSave_CanBeTakenAgainInTheSameRoom()
        {
            var gate = new HideoutRestGate();
            Assert.That(HoldFor(gate, 5, 2f), Is.EqualTo(1));
            Assert.That(HoldFor(gate, 5, 2f), Is.Zero, "spent until given back");

            gate.UnmarkSpent(5);

            Assert.That(HoldFor(gate, 5, 2f), Is.EqualTo(1), "the failed rest did not consume the visit");
            Assert.That(HoldFor(gate, 5, 2f), Is.Zero, "but the retry spends it again");
        }

        [Test]
        public void UnmarkingAnotherRoom_LeavesTheSpentOneSpent()
        {
            var gate = new HideoutRestGate();
            Assert.That(HoldFor(gate, 5, 2f), Is.EqualTo(1));
            gate.UnmarkSpent(7);
            Assert.That(HoldFor(gate, 5, 2f), Is.Zero);
        }

        [Test]
        public void TheRoomOfAContinuedRun_IsAlreadyRestedIn()
        {
            var gate = new HideoutRestGate();
            gate.MarkSpent(5);
            Assert.That(HoldFor(gate, 5, 2f), Is.Zero);
        }
    }
}
