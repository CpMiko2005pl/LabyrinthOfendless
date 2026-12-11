using LabyrinthOfEndless.Player;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Player
{
    /// <summary>The default tuning keeps the numbers from DESIGN.md, chapter 4.1.</summary>
    public sealed class PlayerMovementSettingsTests
    {
        private PlayerMovementSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<PlayerMovementSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_settings);
        }

        [Test]
        public void Defaults_MatchTheDesignDocument()
        {
            Assert.That(_settings.WalkSpeed, Is.EqualTo(3.5f));
            Assert.That(_settings.SprintSpeed, Is.EqualTo(6f));
            Assert.That(_settings.CrouchSpeed, Is.EqualTo(1.8f));
            Assert.That(_settings.SprintDuration, Is.EqualTo(10f));
            Assert.That(_settings.MantleMaxHeight, Is.EqualTo(1.5f));
        }

        [Test]
        public void JumpVelocity_LiftsTheFeetToTheJumpHeight()
        {
            float velocity = _settings.JumpVelocity;
            float apex = velocity * velocity / (2f * _settings.Gravity);

            Assert.That(apex, Is.EqualTo(_settings.JumpHeight).Within(1e-4f));
        }

        [Test]
        public void Body_FitsItsCapsule()
        {
            Assert.That(_settings.CrouchHeight, Is.LessThan(_settings.StandingHeight));
            Assert.That(_settings.CrouchHeight, Is.GreaterThanOrEqualTo(2f * _settings.Radius));
            Assert.That(_settings.CrouchEyeHeight, Is.GreaterThan(0f));
            Assert.That(_settings.StepOffset, Is.LessThan(_settings.MantleMinHeight));
        }
    }
}
