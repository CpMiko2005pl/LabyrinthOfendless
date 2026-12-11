using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Combat
{
    /// <summary>Health, hitboxes and finding what a collider belongs to.</summary>
    public sealed class HealthTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject created in _created)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }

            _created.Clear();
        }

        private GameObject Create(string name, params System.Type[] components)
        {
            var created = new GameObject(name, components);
            _created.Add(created);
            return created;
        }

        private Health CreateHealth(float max)
        {
            var health = Create("Body").AddComponent<Health>();
            health.Initialize(max);
            return health;
        }

        private static DamageInfo Hit(float amount)
        {
            return new DamageInfo(amount, DamageKind.Bullet, Vector3.zero, Vector3.forward, null);
        }

        [Test]
        public void StartsFull()
        {
            Health health = CreateHealth(100f);

            Assert.That(health.Current, Is.EqualTo(100f));
            Assert.That(health.Normalized, Is.EqualTo(1f));
            Assert.That(health.IsDead, Is.False);
        }

        [Test]
        public void Damage_TakesHealthAway_AndIsReported()
        {
            Health health = CreateHealth(100f);
            float reported = 0f;
            health.Damaged += damage => reported = damage.Amount;

            health.ApplyDamage(Hit(30f));

            Assert.That(health.Current, Is.EqualTo(70f));
            Assert.That(reported, Is.EqualTo(30f));
        }

        [Test]
        public void ZeroOrNegativeDamage_IsIgnored()
        {
            Health health = CreateHealth(100f);
            int reports = 0;
            health.Damaged += _ => reports++;

            health.ApplyDamage(Hit(0f));
            health.ApplyDamage(Hit(-10f));

            Assert.That(health.Current, Is.EqualTo(100f));
            Assert.That(reports, Is.Zero);
        }

        [Test]
        public void LethalDamage_KillsOnce_AndLaterHitsAreIgnored()
        {
            Health health = CreateHealth(100f);
            int deaths = 0;
            int hits = 0;
            health.Died += _ => deaths++;
            health.Damaged += _ => hits++;

            health.ApplyDamage(Hit(60f));
            health.ApplyDamage(Hit(60f));
            health.ApplyDamage(Hit(60f));

            Assert.That(health.IsDead, Is.True);
            Assert.That(health.Current, Is.Zero);
            Assert.That(deaths, Is.EqualTo(1));
            Assert.That(hits, Is.EqualTo(2));
        }

        [Test]
        public void Heal_StopsAtTheMaximum()
        {
            Health health = CreateHealth(100f);
            health.ApplyDamage(Hit(30f));

            float restored = health.Heal(50f);

            Assert.That(restored, Is.EqualTo(30f));
            Assert.That(health.Current, Is.EqualTo(100f));
        }

        [Test]
        public void Heal_DoesNotReviveTheDead()
        {
            Health health = CreateHealth(100f);
            health.ApplyDamage(Hit(500f));

            float restored = health.Heal(50f);

            Assert.That(restored, Is.Zero);
            Assert.That(health.IsDead, Is.True);
        }

        [Test]
        public void Hitbox_MultipliesDamage_AndMarksTheBodyPart()
        {
            Health health = CreateHealth(100f);
            var head = Create("Head", typeof(SphereCollider)).AddComponent<Hitbox>();
            head.transform.SetParent(health.transform, false);
            head.Initialize(health, BodyPart.Head, 3f);
            BodyPart reportedPart = BodyPart.Body;
            health.Damaged += damage => reportedPart = damage.BodyPart;

            head.ApplyDamage(Hit(40f));

            Assert.That(health.IsDead, Is.True, "40 x 3 is more than 100");
            Assert.That(reportedPart, Is.EqualTo(BodyPart.Head));
        }

        [Test]
        public void FindTarget_PrefersTheHitboxOnTheCollider_ThenAParentHealth()
        {
            Health health = CreateHealth(100f);
            var torso = Create("Torso", typeof(CapsuleCollider));
            torso.transform.SetParent(health.transform, false);
            var head = Create("Head", typeof(SphereCollider)).AddComponent<Hitbox>();
            head.transform.SetParent(health.transform, false);
            head.Initialize(health, BodyPart.Head, 3f);
            var wall = Create("Wall", typeof(BoxCollider));

            Assert.That(Damage.FindTarget(head.GetComponent<Collider>()), Is.SameAs(head));
            Assert.That(Damage.FindTarget(torso.GetComponent<Collider>()), Is.SameAs(health));
            Assert.That(Damage.FindTarget(wall.GetComponent<Collider>()), Is.Null);
            Assert.That(Damage.FindTarget(null), Is.Null);
        }

        [Test]
        public void TryApply_SkipsTheDeadAndTheLifeless()
        {
            Health health = CreateHealth(100f);
            var torso = Create("Torso", typeof(CapsuleCollider));
            torso.transform.SetParent(health.transform, false);
            var wall = Create("Wall", typeof(BoxCollider));

            Assert.That(Damage.TryApply(wall.GetComponent<Collider>(), Hit(10f)), Is.False);
            Assert.That(Damage.TryApply(torso.GetComponent<Collider>(), Hit(150f)), Is.True);
            Assert.That(Damage.TryApply(torso.GetComponent<Collider>(), Hit(10f)), Is.False, "already dead");
        }
    }
}
