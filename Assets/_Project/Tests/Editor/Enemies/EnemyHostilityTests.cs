using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    /// <summary>Factions fight each other; members of one band do not.</summary>
    public sealed class EnemyHostilityTests
    {
        [Test]
        public void SameFaction_IsNotHostile()
        {
            Assert.That(EnemyHostility.IsHostile(EnemyFaction.Lost, EnemyFaction.Lost), Is.False);
            Assert.That(EnemyHostility.IsHostile(EnemyFaction.Hunter, EnemyFaction.Hunter), Is.False);
        }

        [Test]
        public void HuntersAndLost_AreHostile()
        {
            Assert.That(EnemyHostility.IsHostile(EnemyFaction.Hunter, EnemyFaction.Lost), Is.True);
            Assert.That(EnemyHostility.IsHostile(EnemyFaction.Lost, EnemyFaction.Hunter), Is.True);
        }

        [Test]
        public void HunterDefaults_AreFasterAndCallAllies()
        {
            var config = ScriptableObject.CreateInstance<EnemyConfig>();
            try
            {
                config.ConfigureAsHunterPrototype();
                Assert.That(config.Faction, Is.EqualTo(EnemyFaction.Hunter));
                Assert.That(config.Count, Is.EqualTo(4), "two pairs");
                Assert.That(config.AllyCallRadius, Is.GreaterThan(0f));
                Assert.That(config.ChaseSpeed, Is.GreaterThan(4.4f));
                Assert.That(config.LeashRadius, Is.GreaterThan(45f));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
