using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    /// <summary>Bodies stay, the oldest unseen one goes first, ravens come to fresh ones, hunters search round their dead.</summary>
    public sealed class EnemyCorpsesTests
    {
        [Test]
        public void TooManyBodies_TheOldestUnseenGoesFirst()
        {
            float[] diedAt = { 30f, 10f, 20f, 40f };
            bool[] inView = { false, true, false, false };
            Assert.AreEqual(2, EnemyCorpses.PickToRemove(diedAt, inView), "the oldest one is in view, so the next oldest goes");

            bool[] allSeen = { true, true, true, true };
            Assert.AreEqual(1, EnemyCorpses.PickToRemove(diedAt, allSeen), "when every body is seen, the oldest goes anyway");

            Assert.AreEqual(-1, EnemyCorpses.PickToRemove(new float[0], new bool[0]));
        }

        [Test]
        public void Ravens_ComeAfterAMinute_AndLeaveAStaleBody()
        {
            Assert.IsFalse(EnemyCorpses.WantsCrows(EnemyCorpses.CrowsAfter - 1f));
            Assert.IsTrue(EnemyCorpses.WantsCrows(EnemyCorpses.CrowsAfter + 1f));
            Assert.IsFalse(EnemyCorpses.WantsCrows(EnemyCorpses.FreshFor + 1f));
            Assert.That(EnemyCorpses.CrowsAfter, Is.InRange(45f, 90f), "about a minute");
            Assert.AreNotEqual(EnemyCorpses.GatherKey(5), EnemyCorpses.GatherKey(6));
            Assert.That(EnemyCorpses.GatherKey(-3), Is.GreaterThan(0L), "keys stay apart from small ids other callers use");
        }

        [Test]
        public void AHunter_NoticesADeadAllyInViewOrUnderfoot()
        {
            Vector3 body = new Vector3(5f, 0f, 5f);
            Assert.IsTrue(EnemyCorpses.HunterNotices(body + Vector3.right * 10f, body, true));
            Assert.IsFalse(EnemyCorpses.HunterNotices(body + Vector3.right * 10f, body, false), "a wall between them");
            Assert.IsTrue(EnemyCorpses.HunterNotices(body + Vector3.right * 2f, body, false), "stumbles on it");
            Assert.IsFalse(EnemyCorpses.HunterNotices(body + Vector3.right * 30f, body, true), "too far");
        }

        [Test]
        public void SearchAround_StartsASearchThere_ButNotInAFight()
        {
            EnemyConfig config = ScriptableObject.CreateInstance<EnemyConfig>();
            try
            {
                var machine = new EnemyStateMachine(config, Vector3.zero, 1, (centre, radius) => centre + new Vector3(radius, 0f, 0f));
                Vector3 body = new Vector3(8f, 0f, 3f);
                machine.SearchAround(body);
                Assert.AreEqual(EnemyState.Search, machine.State);
                Assert.AreEqual(body, machine.PointOfInterest);
                Assert.AreEqual(body, machine.Destination);

                var seeing = new EnemySenses { TargetAlive = true, TargetVisible = true, TargetDistance = 10f, TargetPosition = Vector3.forward * 10f };
                machine.Tick(seeing, 0.1f);
                Assert.AreEqual(EnemyState.Chase, machine.State);
                machine.SearchAround(body);
                Assert.AreEqual(EnemyState.Chase, machine.State, "a chase is not dropped for a body");
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void BodiesAreCappedAtTwentyFour()
        {
            Assert.AreEqual(24, EnemyCorpses.MaxBodies);
            Assert.AreEqual(60f, EnemyCorpses.LostDrawRadius);
        }
    }
}
