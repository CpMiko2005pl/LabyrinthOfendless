using System.Net;
using LabyrinthOfEndless.Net.Session;
using LabyrinthOfEndless.Net.Tunnel;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Net
{
    public sealed class JoinCodeTests
    {
        [Test]
        public void ATunnelCode_SurvivesAClumsyPaste()
        {
            JoinCode made = JoinCode.ForTunnel("luck-practice-randy-words", "K7Q2M9XWTA");
            Assert.AreEqual("luck-practice-randy-words-K7Q2M9XWTA", made.Text);
            Assert.IsTrue(JoinCode.TryParse("  \"Luck-Practice-randy-words-k7q2m9xwta\".\n", out JoinCode read));
            Assert.AreEqual(made.Text, read.Text);
            Assert.AreEqual("wss://luck-practice-randy-words.trycloudflare.com/", read.Address.AbsoluteUri);
        }

        [Test]
        public void ALanCode_LeadsOnlyIntoAHomeNetwork()
        {
            JoinCode made = JoinCode.ForLan(IPAddress.Parse("192.168.1.5"), 47800, "K7Q2M9XWTA");
            Assert.IsTrue(JoinCode.TryParse(made.Text, out JoinCode read));
            Assert.AreEqual("ws://192.168.1.5:47800/", read.Address.AbsoluteUri);
            Assert.IsTrue(read.IsLan);
            Assert.IsFalse(JoinCode.TryParse("lan-8-8-8-8-47800-K7Q2M9XWTA", out _), "a public address");
            Assert.IsFalse(JoinCode.TryParse("lan-192-168-1-5-80-K7Q2M9XWTA", out _), "a system port");
            Assert.IsFalse(JoinCode.TryParse("lan-192-168-1-300-47800-K7Q2M9XWTA", out _));
        }

        [TestCase("")]
        [TestCase("ahoj")]
        [TestCase("luck-practice-randy-words")]
        [TestCase("https://evil.example/luck-a-K7Q2M9XWTA")]
        [TestCase("luck.evil/a-b-K7Q2M9XWT@")]
        public void AnythingElse_IsNotACode(string pasted)
        {
            Assert.IsFalse(JoinCode.TryParse(pasted, out _));
        }

        [Test]
        public void Secrets_AreLongAndDiffer()
        {
            Assert.AreEqual(JoinCode.SecretLength, JoinCode.NewSecret().Length);
            Assert.AreNotEqual(JoinCode.NewSecret(), JoinCode.NewSecret());
        }

        [Test]
        public void TheTunnelAddress_IsFoundInTheProgramsOutput()
        {
            Assert.AreEqual("luck-distribute-practice-randy", QuickTunnel.FindLabel("2026 INF |  https://luck-distribute-practice-randy.trycloudflare.com   |"));
            Assert.IsNull(QuickTunnel.FindLabel("ERR failed to request https://api.trycloudflare.com/tunnel"));
        }
    }
}
