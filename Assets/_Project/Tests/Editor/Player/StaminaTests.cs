using LabyrinthOfEndless.Player;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Player
{
    /// <summary>Sprint stamina: 10 s of sprint, 1 s rest before refilling, 8 s to refill, locked below 25% after running out.</summary>
    public sealed class StaminaTests
    {
        private const float Step = 0.02f;

        private static Stamina Create()
        {
            return new Stamina(sprintDuration: 10f, recoveryDuration: 8f, recoveryDelay: 1f, resumeThreshold: 0.25f);
        }

        private static void Run(Stamina stamina, float seconds, bool sprinting)
        {
            int steps = Mathf.RoundToInt(seconds / Step);
            for (int i = 0; i < steps; i++)
            {
                stamina.Tick(Step, sprinting);
            }
        }

        [Test]
        public void StartsFull()
        {
            Stamina stamina = Create();

            Assert.That(stamina.Normalized, Is.EqualTo(1f));
            Assert.That(stamina.CanSprint, Is.True);
        }

        [Test]
        public void FullStamina_LastsTheSprintDuration()
        {
            Stamina stamina = Create();

            Run(stamina, 9.9f, sprinting: true);
            Assert.That(stamina.CanSprint, Is.True);

            Run(stamina, 0.2f, sprinting: true);
            Assert.That(stamina.CanSprint, Is.False);
            Assert.That(stamina.IsExhausted, Is.True);
        }

        [Test]
        public void Recovery_WaitsForTheDelay()
        {
            Stamina stamina = Create();
            Run(stamina, 5f, sprinting: true);
            float afterSprint = stamina.Normalized;

            Run(stamina, 0.9f, sprinting: false);
            Assert.That(stamina.Normalized, Is.EqualTo(afterSprint).Within(1e-5f));

            Run(stamina, 0.5f, sprinting: false);
            Assert.That(stamina.Normalized, Is.GreaterThan(afterSprint));
        }

        [Test]
        public void Recovery_FromEmpty_TakesTheRecoveryDuration()
        {
            Stamina stamina = Create();
            Run(stamina, 10.1f, sprinting: true);

            Run(stamina, 1f + 7.8f, sprinting: false);
            Assert.That(stamina.Normalized, Is.LessThan(1f));

            Run(stamina, 0.4f, sprinting: false);
            Assert.That(stamina.Normalized, Is.EqualTo(1f));
        }

        [Test]
        public void Exhausted_CannotSprintUntilTheResumeThreshold()
        {
            Stamina stamina = Create();
            Run(stamina, 10.1f, sprinting: true);

            // About 20% refilled.
            Run(stamina, 1f + 1.6f, sprinting: false);
            Assert.That(stamina.CanSprint, Is.False);

            // About 30% refilled.
            Run(stamina, 0.8f, sprinting: false);
            Assert.That(stamina.CanSprint, Is.True);
            Assert.That(stamina.IsExhausted, Is.False);
        }

        [Test]
        public void HoldingSprintWhileExhausted_StillRefills()
        {
            Stamina stamina = Create();
            Run(stamina, 10.1f, sprinting: true);
            float empty = stamina.Normalized;

            Run(stamina, 2f, sprinting: true);

            Assert.That(stamina.Normalized, Is.GreaterThan(empty));
        }
    }
}
