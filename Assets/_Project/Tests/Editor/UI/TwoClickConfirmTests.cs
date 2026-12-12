using LabyrinthOfEndless.UI;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    public sealed class TwoClickConfirmTests
    {
        [Test]
        public void FirstClickArms_SecondConfirms()
        {
            var confirm = new TwoClickConfirm();
            Assert.That(confirm.Click(10f), Is.False);
            Assert.That(confirm.IsArmed);
            Assert.That(confirm.Click(11f), Is.True);
            Assert.That(confirm.IsArmed, Is.False);
        }

        [Test]
        public void ALateSecondClick_ArmsAgainInsteadOfConfirming()
        {
            var confirm = new TwoClickConfirm(5f);
            confirm.Click(10f);
            Assert.That(confirm.Click(20f), Is.False);
            Assert.That(confirm.Click(21f), Is.True);
        }
    }
}
