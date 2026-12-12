using System;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Traps;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Traps
{
    /// <summary>
    /// The supplies hint has one extra prompt slot that several fields chain into. Hooking on every
    /// player spawn once made two fields remember each other and recurse forever (review 12-12b, item 1).
    /// </summary>
    public sealed class TrapHintHookTests
    {
        private Func<string> _savedPrompt;
        private Func<float> _savedProgress;

        // A field that re-chains itself on every spawn, the way the traders did.
        private static Func<string> s_otherPrompt;
        private static Func<string> s_otherPrevious;
        private static Func<float> s_otherProgress;
        private static Func<float> s_otherPreviousProgress;

        [SetUp]
        public void Save()
        {
            _savedPrompt = PlayerSupplies.ExtraPrompt;
            _savedProgress = PlayerSupplies.ExtraProgress;
            TrapField.ResetHintHookForTests();
            s_otherPrompt = () => s_otherPrevious?.Invoke() ?? string.Empty;
            s_otherProgress = () => s_otherPreviousProgress?.Invoke() ?? 0f;
            s_otherPrevious = null;
            s_otherPreviousProgress = null;
            PlayerSupplies.ExtraPrompt = () => "base";
            PlayerSupplies.ExtraProgress = () => 0.25f;
        }

        [TearDown]
        public void Restore()
        {
            TrapField.ResetHintHookForTests();
            PlayerSupplies.ExtraPrompt = _savedPrompt;
            PlayerSupplies.ExtraProgress = _savedProgress;
        }

        private static void HookOther()
        {
            if (PlayerSupplies.ExtraPrompt != s_otherPrompt)
            {
                s_otherPrevious = PlayerSupplies.ExtraPrompt;
                PlayerSupplies.ExtraPrompt = s_otherPrompt;
            }

            if (PlayerSupplies.ExtraProgress != s_otherProgress)
            {
                s_otherPreviousProgress = PlayerSupplies.ExtraProgress;
                PlayerSupplies.ExtraProgress = s_otherProgress;
            }
        }

        [Test]
        public void HookingOnEverySpawnKeepsTheChainAndTheFirstPrompt()
        {
            for (int spawn = 0; spawn < 3; spawn++)
            {
                TrapField.HookHint();
                HookOther();
            }

            Assert.AreEqual("base", PlayerSupplies.ExtraPrompt());
            Assert.AreEqual(0.25f, PlayerSupplies.ExtraProgress());
        }

        [Test]
        public void ACycleClosedByAnotherFieldEndsInsteadOfOverflowing()
        {
            for (int spawn = 0; spawn < 3; spawn++)
            {
                HookOther();
                TrapField.HookHint();
            }

            // The other field re-chained behind the bell lines and lost "base"; the guard still ends the call.
            Assert.DoesNotThrow(() => PlayerSupplies.ExtraPrompt());
            Assert.DoesNotThrow(() => PlayerSupplies.ExtraProgress());
        }

        [Test]
        public void HookingTwiceAloneChainsOnce()
        {
            TrapField.HookHint();
            Func<string> first = PlayerSupplies.ExtraPrompt;
            TrapField.HookHint();
            Assert.AreSame(first, PlayerSupplies.ExtraPrompt);
            Assert.AreEqual("base", PlayerSupplies.ExtraPrompt());
        }
    }
}
