using LabyrinthOfEndless.Weapons;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Weapons
{
    /// <summary>Spread grows with quick shots, movement, jumping and shaking hands, and shrinks down the sights.</summary>
    public sealed class PistolAccuracyTests
    {
        private PistolConfig _config;
        private PistolAccuracy _accuracy;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<PistolConfig>();
            _accuracy = new PistolAccuracy(_config);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void AimingDownTheSights_IsMoreAccurateThanFromTheHip()
        {
            Assert.That(_accuracy.Spread(1f, 0f, false), Is.LessThan(_accuracy.Spread(0f, 0f, false)));
        }

        [Test]
        public void QuickShots_HeatUp_AndCoolDownAgain()
        {
            float cold = _accuracy.Spread(0f, 0f, false);
            _accuracy.OnShot();
            _accuracy.OnShot();
            float hot = _accuracy.Spread(0f, 0f, false);

            for (int i = 0; i < 100; i++)
            {
                _accuracy.Tick(0.02f, sprinting: false);
            }

            Assert.That(hot, Is.GreaterThan(cold));
            Assert.That(_accuracy.Spread(0f, 0f, false), Is.EqualTo(cold).Within(1e-4f));
        }

        [Test]
        public void MovingAndJumping_SpreadShots()
        {
            float still = _accuracy.Spread(0f, 0f, false);

            Assert.That(_accuracy.Spread(0f, 1f, false), Is.GreaterThan(still));
            Assert.That(_accuracy.Spread(0f, 0f, true), Is.GreaterThan(still));
        }

        [Test]
        public void Sprinting_LeavesTheHandsShaking_ForAFewSeconds()
        {
            for (int i = 0; i < 150; i++)
            {
                _accuracy.Tick(0.02f, sprinting: true);
            }

            float afterSprint = _accuracy.Tremor;
            for (int i = 0; i < 50; i++)
            {
                _accuracy.Tick(0.02f, sprinting: false);
            }

            float aSecondLater = _accuracy.Tremor;
            for (int i = 0; i < 200; i++)
            {
                _accuracy.Tick(0.02f, sprinting: false);
            }

            Assert.That(afterSprint, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(aSecondLater, Is.GreaterThan(0.5f));
            Assert.That(_accuracy.Tremor, Is.Zero);
        }

        [Test]
        public void Deviate_StaysInsideTheCone()
        {
            const float spread = 3f;
            for (int i = 0; i <= 10; i++)
            {
                for (int j = 0; j <= 10; j++)
                {
                    Vector3 direction = PistolAccuracy.Deviate(Vector3.forward, Vector3.up, Vector3.right, spread, i / 10f, j / 10f);
                    Assert.That(Vector3.Angle(Vector3.forward, direction), Is.LessThanOrEqualTo(spread + 0.01f));
                }
            }

            Assert.That(Vector3.Angle(Vector3.forward, PistolAccuracy.Deviate(Vector3.forward, Vector3.up, Vector3.right, spread, 1f, 0.3f)), Is.EqualTo(spread).Within(0.05f));
        }
    }
}
