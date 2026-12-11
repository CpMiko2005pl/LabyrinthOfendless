using LabyrinthOfEndless.Player;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Player
{
    /// <summary>Fall damage: nothing from short drops, everything from very long ones.</summary>
    public sealed class PlayerHealthSettingsTests
    {
        private PlayerHealthSettings _health;
        private PlayerMovementSettings _movement;

        [SetUp]
        public void SetUp()
        {
            _health = ScriptableObject.CreateInstance<PlayerHealthSettings>();
            _movement = ScriptableObject.CreateInstance<PlayerMovementSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_health);
            Object.DestroyImmediate(_movement);
        }

        private float LandingSpeedAfterDrop(float metres)
        {
            return Mathf.Sqrt(2f * _movement.Gravity * metres);
        }

        [Test]
        public void ClimbableHeights_AndJumps_DoNoHarm()
        {
            float fromLedge = LandingSpeedAfterDrop(_movement.MantleMaxHeight + _movement.JumpHeight);

            Assert.That(_health.FallDamageFor(fromLedge), Is.Zero);
        }

        [Test]
        public void TenMetreDrop_Kills()
        {
            Assert.That(_health.FallDamageFor(LandingSpeedAfterDrop(10f)), Is.GreaterThanOrEqualTo(_health.MaxHealth));
        }

        [Test]
        public void Damage_GrowsWithFallSpeed()
        {
            float fourMetres = _health.FallDamageFor(LandingSpeedAfterDrop(4f));
            float sixMetres = _health.FallDamageFor(LandingSpeedAfterDrop(6f));

            Assert.That(fourMetres, Is.GreaterThan(0f));
            Assert.That(sixMetres, Is.GreaterThan(fourMetres));
            Assert.That(sixMetres, Is.LessThan(_health.MaxHealth));
        }
    }
}
