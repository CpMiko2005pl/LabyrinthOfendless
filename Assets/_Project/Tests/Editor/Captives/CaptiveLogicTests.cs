using System.Collections.Generic;
using LabyrinthOfEndless.Captives;
using UnityEngine.AI;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Items;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Captives
{
    public sealed class CaptiveLogicTests
    {
        private const float Frame = 1f / 50f;

        [Test]
        public void PadlockGivesAfterFourSecondsHeld()
        {
            var pick = new LockPick();
            LockPickStep first = pick.Step(true, true, Frame);
            Assert.That(first.Started && first.Noise, Is.True);
            int opened = 0;
            int noises = 1;
            float time = Frame;
            while (time < LockPick.Seconds + 1f)
            {
                LockPickStep step = pick.Step(true, true, Frame);
                time += Frame;
                opened += step.Opened ? 1 : 0;
                noises += step.Noise ? 1 : 0;
                if (step.Opened)
                {
                    Assert.That(time, Is.EqualTo(LockPick.Seconds).Within(Frame * 1.5f));
                }
            }

            Assert.That(opened, Is.EqualTo(1));
            Assert.That(pick.IsOpen, Is.True);
            Assert.That(noises, Is.EqualTo(1 + Mathf.FloorToInt((LockPick.Seconds - Frame) / LockPick.NoiseInterval)));
        }

        [Test]
        public void LettingGoOrWalkingAwayLosesTheWork()
        {
            var pick = new LockPick();
            for (int i = 0; i < 100; i++)
            {
                pick.Step(true, true, Frame);
            }

            Assert.That(pick.Progress, Is.GreaterThan(0.4f));
            LockPickStep released = pick.Step(false, true, Frame);
            Assert.That(released.Stopped, Is.True);
            Assert.That(pick.Progress, Is.Zero);
            Assert.That(pick.IsWorking, Is.False);

            Assert.That(pick.Step(true, true, Frame).Started, Is.True);
            LockPickStep away = pick.Step(true, false, Frame);
            Assert.That(away.Stopped, Is.True);
            Assert.That(pick.Progress, Is.Zero);
            Assert.That(pick.Step(false, false, Frame).Stopped, Is.False, "stopped only once");
        }

        [Test]
        public void TheCagesOwnDoorDoesNotHideItsPadlock()
        {
            // Seen in Play: on an oblique aim the ray met the door collider before the small lock
            // trigger, so the prompt never showed. The cage's own door may sit closer; a wall may not.
            var root = new GameObject("CageRoot");
            var cage = root.AddComponent<CaptiveCage>();
            var door = new GameObject("Door");
            door.transform.SetParent(root.transform, false);
            door.transform.position = new Vector3(0f, 1f, 0.5f);
            door.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 0.05f);
            var trigger = new GameObject("LockTrigger");
            trigger.transform.SetParent(root.transform, false);
            trigger.transform.position = new Vector3(0f, 1f, 0.62f);
            var triggerBox = trigger.AddComponent<BoxCollider>();
            triggerBox.isTrigger = true;
            triggerBox.size = new Vector3(0.3f, 0.3f, 0.1f);
            var byCollider = new Dictionary<Collider, CaptiveCage> { { triggerBox, cage } };
            var buffer = new RaycastHit[8];
            try
            {
                Physics.SyncTransforms();
                int hits = Physics.RaycastNonAlloc(new Vector3(0f, 1f, -2f), Vector3.forward, buffer, 5f,
                    ~0, QueryTriggerInteraction.Collide);
                Assert.That(CaptiveField.PickLock(buffer, hits, byCollider), Is.SameAs(cage),
                    "the door is closer but belongs to the same cage");

                var wall = new GameObject("Wall");
                wall.transform.position = new Vector3(0f, 1f, 0.3f);
                wall.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 0.05f);
                try
                {
                    Physics.SyncTransforms();
                    hits = Physics.RaycastNonAlloc(new Vector3(0f, 1f, -2f), Vector3.forward, buffer, 5f,
                        ~0, QueryTriggerInteraction.Collide);
                    Assert.That(CaptiveField.PickLock(buffer, hits, byCollider), Is.Null,
                        "a nearer wall hides the padlock");
                }
                finally
                {
                    Object.DestroyImmediate(wall);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AnOpenLockDoesNothingMore()
        {
            var pick = new LockPick();
            pick.SetOpen();
            LockPickStep step = pick.Step(true, true, Frame);
            Assert.That(step.Started || step.Opened || step.Noise || step.Stopped, Is.False);
        }

        [Test]
        public void ThiefTakesOnlyWhatThePocketsHold()
        {
            Assert.That(CaptiveTheft.Choose(0, 0, 0, 0, 0.5f), Is.Null);
            for (float roll = 0f; roll <= 1f; roll += 0.05f)
            {
                Assert.That(CaptiveTheft.Choose(0, 0, 3, 0, roll), Is.EqualTo(SupplyKind.Stone));
                SupplyKind? kind = CaptiveTheft.Choose(1, 0, 0, 10, roll);
                Assert.That(kind == SupplyKind.Bandage || kind == SupplyKind.Chalk, Is.True);
            }

            // Bandages and flares weigh twice as much as stones and chalk.
            Assert.That(CaptiveTheft.Choose(1, 1, 1, 1, 0.1f), Is.EqualTo(SupplyKind.Bandage));
            Assert.That(CaptiveTheft.Choose(1, 1, 1, 1, 0.5f), Is.EqualTo(SupplyKind.Flare));
            Assert.That(CaptiveTheft.Choose(1, 1, 1, 1, 0.7f), Is.EqualTo(SupplyKind.Stone));
            Assert.That(CaptiveTheft.Choose(1, 1, 1, 1, 0.95f), Is.EqualTo(SupplyKind.Chalk));
        }

        [Test]
        public void ThiefEmptiesOneThingFromRealPockets()
        {
            var bag = new Supplies();
            bag.Take(SupplyKind.Chalk, null);
            Assert.That(bag.Chalk, Is.EqualTo(Supplies.ChalkPerStick));
            Assert.That(CaptiveTheft.Steal(bag, 0.5f), Is.EqualTo(SupplyKind.Chalk));
            Assert.That(bag.Chalk, Is.Zero, "a whole stick");

            bag.Take(SupplyKind.Bandage, null);
            bag.Take(SupplyKind.Bandage, null);
            bag.Take(SupplyKind.Stone, null);
            Assert.That(CaptiveTheft.Steal(bag, 0.1f), Is.EqualTo(SupplyKind.Bandage));
            Assert.That(bag.Bandages, Is.EqualTo(1));
            Assert.That(bag.Stones, Is.EqualTo(Supplies.StonesPerFind));
            Assert.That(CaptiveTheft.Steal(bag, 0.99f), Is.EqualTo(SupplyKind.Stone));
            Assert.That(bag.Stones, Is.EqualTo(Supplies.StonesPerFind - 1));
            Assert.That(CaptiveTheft.Steal(null, 0.5f), Is.Null);
        }

        [Test]
        public void OpenedCagesAreRememberedUntilTheRunEnds()
        {
            CaptiveMemory.Reset();
            Assert.That(CaptiveMemory.MarkOpened(42L), Is.True);
            Assert.That(CaptiveMemory.MarkOpened(42L), Is.False);
            Assert.That(CaptiveMemory.IsOpened(42L), Is.True);
            Assert.That(CaptiveMemory.IsOpened(43L), Is.False);
            CaptiveMemory.Reset();
            Assert.That(CaptiveMemory.IsOpened(42L), Is.False);
            Assert.That(CaptiveMemory.OpenedCount, Is.Zero);
        }

        [Test]
        public void HelperLuresOnlyHuntersOnTheProwl()
        {
            Assert.That(CaptiveChoices.IsHunting(EnemyState.Chase), Is.True);
            Assert.That(CaptiveChoices.IsHunting(EnemyState.Investigate), Is.True);
            Assert.That(CaptiveChoices.IsHunting(EnemyState.Track), Is.True);
            Assert.That(CaptiveChoices.IsHunting(EnemyState.Idle), Is.False);
            Assert.That(CaptiveChoices.IsHunting(EnemyState.Wander), Is.False);
            Assert.That(CaptiveChoices.IsHunting(EnemyState.Dead), Is.False);
            bool shout = false, stone = false;
            for (int seed = 0; seed < 64; seed++)
            {
                shout |= CaptiveChoices.PickLure(seed * 977) == LureKind.Shout;
                stone |= CaptiveChoices.PickLure(seed * 977) == LureKind.Stone;
            }

            Assert.That(shout && stone, Is.True);
        }

        [Test]
        public void StoneLandsAwayFromThePlayerPastTheHunter()
        {
            var hunter = new Vector3(10f, 0f, 0f);
            var player = Vector3.zero;
            foreach (float side in new[] { -12f, 12f })
            {
                Vector3 target = CaptiveChoices.StoneTarget(hunter, player, side, 5f);
                Assert.That((target - player).magnitude, Is.GreaterThan((hunter - player).magnitude + 4f));
            }
        }

        [Test]
        public void HighArcCarriesTheThrowToItsMark()
        {
            foreach (float distance in new[] { 6f, 12f, 18f })
            {
                var from = new Vector3(0f, 1.7f, 0f);
                var target = new Vector3(distance * 0.6f, 1.7f, distance * 0.8f);
                Vector3 velocity = CaptiveChoices.ThrowVelocity(from, target, 15f, out float flight);
                Vector3 landed = from + velocity * flight - 0.5f * 9.81f * flight * flight * Vector3.up;
                Assert.That((landed - target).magnitude, Is.LessThan(0.3f), "distance " + distance);
                Assert.That(velocity.y / velocity.magnitude, Is.GreaterThan(0.7f), "a high throw, over the walls");
            }

            Assert.That(Vector3.Dot(CaptiveChoices.FleeHeading(0f), Vector3.forward), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void AShiftOffTheNavMesh_KeepsTheAgentEnabled_AndMovesTheBody()
        {
            // EditMode has no baked NavMesh under the captive, so the Warp at a Shift can only
            // fail - exactly the case from the review. The agent must stay enabled (and be put
            // back on the mesh once there is ground again), never switched off for good.
            var root = new GameObject("Captive");
            try
            {
                Captive captive = root.AddComponent<Captive>();
                var agent = root.AddComponent<NavMeshAgent>();
                Assert.That(agent.enabled, Is.True);
                Assert.That(agent.isOnNavMesh, Is.False, "there is no NavMesh in this test");

                var field = typeof(Captive).GetField("_agent",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Assert.That(field, Is.Not.Null);
                field.SetValue(captive, agent);

                root.transform.position = new Vector3(1f, 0f, 2f);
                captive.Shift(new Vector3(10f, 0f, -4f));

                Assert.That(root.transform.position, Is.EqualTo(new Vector3(11f, 0f, -2f)));
                Assert.That(agent.enabled, Is.True, "a failed Warp must not disable the agent forever");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
