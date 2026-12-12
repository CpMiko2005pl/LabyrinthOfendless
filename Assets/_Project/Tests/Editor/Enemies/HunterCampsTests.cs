using System.Collections.Generic;
using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    public sealed class HunterCampsTests
    {
        [Test]
        public void Order_PutsSpotsByFiresFirst_ThenTheFarthest_AndSkipsSpotsNearThePlayer()
        {
            var spots = new List<Vector3>
            {
                new Vector3(10f, 0f, 0f),   // 0: too close to the player
                new Vector3(60f, 0f, 0f),   // 1: plain
                new Vector3(80f, 0f, 0f),   // 2: beside a fire
                new Vector3(120f, 0f, 0f),  // 3: plain, farthest
            };
            var fires = new List<Vector3> { new Vector3(85f, 0f, 5f) };
            var order = new List<int>();
            HunterCamps.Order(spots, fires, Vector3.zero, order);
            Assert.That(order, Is.EqualTo(new[] { 2, 3, 1 }));
        }

        [Test]
        public void CampAt_GathersAtTheNearestFireInReach()
        {
            var fires = new List<Vector3> { new Vector3(30f, 0f, 0f), new Vector3(5f, 0f, 0f) };
            Assert.That(HunterCamps.CampAt(Vector3.zero, fires), Is.EqualTo(new Vector3(5f, 0f, 0f)));
            Assert.That(HunterCamps.CampAt(new Vector3(0f, 0f, 100f), fires), Is.EqualTo(new Vector3(0f, 0f, 100f)));
        }

        [Test]
        public void TheLost_KeepAwayFromLivingHunters()
        {
            var hunters = new List<Vector3> { new Vector3(0f, 0f, 0f) };
            Assert.That(HunterCamps.NearAny(new Vector3(HunterCamps.LostKeepAway - 1f, 0f, 0f), hunters, HunterCamps.LostKeepAway), Is.True);
            Assert.That(HunterCamps.NearAny(new Vector3(HunterCamps.LostKeepAway + 1f, 0f, 0f), hunters, HunterCamps.LostKeepAway), Is.False);
        }

        [Test]
        public void ASpotTakenByHunters_CannotTakeTheLost_AndADeadCampStaysEmpty()
        {
            // Both factions reserve through the same LostPopulation (EnemyBootstrap.ReserveSpot).
            var population = new LostPopulation();
            Assert.That(population.TryReserve(7), Is.True, "hunters take spot 7");
            Assert.That(population.TryReserve(7), Is.False, "the Lost cannot start on it");
            population.Kill(7);
            population.Release(7);
            Assert.That(population.TryReserve(7), Is.False, "a pair that died is not replaced in this run");
            var killed = new List<long>();
            population.CopyKilled(killed);
            Assert.That(killed, Does.Contain(7L), "and the save remembers it");
        }
    }
}
