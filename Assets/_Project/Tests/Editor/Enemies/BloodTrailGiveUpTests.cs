using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Enemies
{
    /// <summary>A hunter stuck on a blood trail gives it up instead of circling it while the drops last (review 12-12b, item 3).</summary>
    public sealed class BloodTrailGiveUpTests
    {
        private static BloodTrail Trail(int drops)
        {
            var trail = new BloodTrail();
            for (int i = 0; i < drops; i++)
            {
                trail.Add(new Vector3(i * 2f, 0f, 0f), Vector3.up, 0.3f, 0);
            }

            return trail;
        }

        [Test]
        public void AfterGivingUp_TheSameDropsAreNotPickedUpAgain()
        {
            BloodTrail trail = Trail(6);
            var scent = new BloodTrailScent();
            Assert.That(scent.Sniff(trail, EnemyState.Search, new Vector3(1f, 0f, 0f), false, out _), Is.True, "noticed while searching");

            scent.GiveUp(trail);
            Assert.That(scent.Sniff(trail, EnemyState.Search, new Vector3(1f, 0f, 0f), false, out _), Is.False);
            Assert.That(scent.Sniff(trail, EnemyState.Search, new Vector3(9f, 0f, 0f), false, out _), Is.False, "nor further along");
        }

        [Test]
        public void ANewerDrop_IsStillNoticedAfterGivingUp()
        {
            BloodTrail trail = Trail(4);
            var scent = new BloodTrailScent();
            scent.GiveUp(trail);
            trail.Add(new Vector3(20f, 0f, 0f), Vector3.up, 0.3f, 0);
            Assert.That(scent.Sniff(trail, EnemyState.Search, new Vector3(19f, 0f, 0f), false, out _), Is.True);
        }

        [Test]
        public void GivingUpWithoutATrail_DoesNothing()
        {
            var scent = new BloodTrailScent();
            Assert.DoesNotThrow(() => scent.GiveUp(null));
            Assert.That(scent.Sniff(Trail(3), EnemyState.Search, Vector3.zero, false, out _), Is.True);
        }
    }
}
