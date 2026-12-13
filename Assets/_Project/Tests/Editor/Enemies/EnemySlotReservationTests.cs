using System.Collections.Generic;
using LabyrinthOfEndless.Enemies;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    /// <summary>
    /// The living-enemy limit (EnemyBootstrap.MaxEnemies) must hold for every order in which the
    /// spawners arrive: hunting pairs and Cultist processions spread their spawns over frames, so
    /// they reserve their slots up front instead of rechecking the limit at the last member.
    /// </summary>
    public sealed class EnemySlotReservationTests
    {
        [SetUp]
        public void ClearLedger()
        {
            EnemyBootstrap.ReleaseReservedSlots(EnemyBootstrap.ReservedSlots);
        }

        [TearDown]
        public void RestoreLedger()
        {
            EnemyBootstrap.ReleaseReservedSlots(EnemyBootstrap.ReservedSlots);
        }

        [Test]
        public void PairReservedSlotsBlockASentryBetweenItsMembers()
        {
            // The report's order (docs/proba-gry-2026-12-13.md): a pair starts at 10 living,
            // its first member stands, a catwalk sentry arrives, then the second member lands.
            var sim = new Sim(10);
            Assert.IsTrue(Reserve(sim, 2), "the pair fits at 10 living");
            SpawnFromReservation(sim);
            Assert.AreEqual(11, sim.Living);
            Assert.IsFalse(Reserve(sim, 1), "the sentry must not take the slot reserved for the second hunter");
            SpawnFromReservation(sim);
            Assert.AreEqual(EnemyBootstrap.MaxEnemies, sim.Living);
            Assert.AreEqual(0, sim.Reserved);
        }

        [Test]
        public void EveryArrivalOrderKeepsTheLivingCountAtTheLimit()
        {
            // Actors: 0 pair (2, over 2 frames), 1 sentry (1), 2 Lost batch (3),
            // 3 Cultist procession (5, over 5 frames), 4 prisoner (no enemy slot).
            int[] actors = { 0, 1, 2, 3, 4 };
            foreach (int startLiving in new[] { 0, 9 })
            {
                foreach (int[] order in Permutations(actors))
                {
                    // Nobody split: each actor runs to completion in this order.
                    RunOrder(order, splitActor: -1, startLiving);
                    // Worst case: the pair is split around all the others.
                    RunOrder(order, splitActor: 0, startLiving);
                    // Worst case: the procession is split around all the others.
                    RunOrder(order, splitActor: 3, startLiving);
                }
            }
        }

        [Test]
        public void LedgerReserveConsumeAndReleaseAgainstTheRealCap()
        {
            int room = EnemyBootstrap.MaxEnemies - EnemyBootstrap.LivingCount - EnemyBootstrap.ReservedSlots;
            Assert.Greater(room, 0, "the test scene must start below the cap");
            Assert.IsTrue(EnemyBootstrap.TryReserveSlots(room));
            Assert.IsFalse(EnemyBootstrap.TryReserveSlots(1), "a full ledger grants nothing more");
            EnemyBootstrap.ConsumeReservedSlot();
            Assert.IsTrue(EnemyBootstrap.TryReserveSlots(1), "consuming a reservation frees exactly its slot");
            Assert.IsFalse(EnemyBootstrap.TryReserveSlots(1));
            EnemyBootstrap.ReleaseReservedSlots(2);
            Assert.IsTrue(EnemyBootstrap.TryReserveSlots(2), "releasing reservations frees their slots");
            EnemyBootstrap.ReleaseReservedSlots(EnemyBootstrap.ReservedSlots);
            Assert.AreEqual(0, EnemyBootstrap.ReservedSlots);
        }

        [Test]
        public void ReservingNothingOrLessThanNothingIsHarmless()
        {
            Assert.IsTrue(EnemyBootstrap.TryReserveSlots(0));
            Assert.IsFalse(EnemyBootstrap.TryReserveSlots(-1));
            EnemyBootstrap.ReleaseReservedSlots(-3);
            EnemyBootstrap.ConsumeReservedSlot();
            Assert.AreEqual(0, EnemyBootstrap.ReservedSlots);
        }

        private static void RunOrder(int[] order, int splitActor, int startLiving)
        {
            var sim = new Sim(startLiving);
            if (splitActor >= 0)
            {
                StartSplit(sim, splitActor);
            }

            for (int i = 0; i < order.Length; i++)
            {
                if (order[i] == splitActor)
                {
                    continue;
                }

                RunActor(sim, order[i]);
            }

            if (splitActor >= 0)
            {
                FinishSplit(sim, splitActor);
            }

            Assert.LessOrEqual(sim.Living, EnemyBootstrap.MaxEnemies,
                $"order {string.Join(",", order)} split {splitActor} from {startLiving} living");
            Assert.AreEqual(0, sim.Reserved,
                $"order {string.Join(",", order)} split {splitActor} from {startLiving} living must not leak reservations");
        }

        // A multi-frame spawner between its first frames: reserves everything, spawns one member.
        private static void StartSplit(Sim sim, int actor)
        {
            int count = actor == 0 ? 2 : 5;
            if (Reserve(sim, count))
            {
                SpawnFromReservation(sim);
                sim.SplitRemaining = count - 1;
            }
        }

        private static void FinishSplit(Sim sim, int actor)
        {
            for (int i = 0; i < sim.SplitRemaining; i++)
            {
                SpawnFromReservation(sim);
            }

            sim.SplitRemaining = 0;
        }

        private static void RunActor(Sim sim, int actor)
        {
            switch (actor)
            {
                case 0: // hunting pair, both members now
                    if (Reserve(sim, 2))
                    {
                        SpawnFromReservation(sim);
                        SpawnFromReservation(sim);
                    }

                    break;
                case 1: // catwalk sentry
                    if (Reserve(sim, 1))
                    {
                        SpawnFromReservation(sim);
                    }

                    break;
                case 2: // Lost batch
                    if (Reserve(sim, 3))
                    {
                        SpawnFromReservation(sim);
                        SpawnFromReservation(sim);
                        SpawnFromReservation(sim);
                    }

                    break;
                case 3: // Cultist procession, every member now
                    if (Reserve(sim, 5))
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            SpawnFromReservation(sim);
                        }
                    }

                    break;
                default: // a prisoner is no EnemyCharacter: it takes no enemy slot
                    break;
            }
        }

        private static bool Reserve(Sim sim, int count)
        {
            if (!EnemyBootstrap.CanReserveSlots(sim.Living, sim.Reserved, count))
            {
                return false;
            }

            sim.Reserved += count;
            return true;
        }

        private static void SpawnFromReservation(Sim sim)
        {
            Assert.Greater(sim.Reserved, 0, "a spawn must consume a reservation");
            sim.Reserved--;
            sim.Living++;
            Assert.LessOrEqual(sim.Living, EnemyBootstrap.MaxEnemies);
        }

        private static IEnumerable<int[]> Permutations(int[] items)
        {
            if (items.Length <= 1)
            {
                yield return (int[])items.Clone();
                yield break;
            }

            for (int i = 0; i < items.Length; i++)
            {
                var rest = new List<int>(items);
                rest.RemoveAt(i);
                foreach (int[] tail in Permutations(rest.ToArray()))
                {
                    var order = new List<int> { items[i] };
                    order.AddRange(tail);
                    yield return order.ToArray();
                }
            }
        }

        private sealed class Sim
        {
            public Sim(int living)
            {
                Living = living;
            }

            public int Living;
            public int Reserved;
            public int SplitRemaining;
        }
    }
}
