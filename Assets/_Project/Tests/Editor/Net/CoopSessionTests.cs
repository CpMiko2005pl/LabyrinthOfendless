using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using LabyrinthOfEndless.Net;
using LabyrinthOfEndless.Net.Session;
using LabyrinthOfEndless.Net.Transport;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LabyrinthOfEndless.Tests.Editor.Net
{
    /// <summary>Host and guests over real sockets on this computer, without the tunnel.</summary>
    public sealed class CoopSessionTests
    {
        private static readonly GameVersion Version = new GameVersion(GameVersion.Protocol, "0.9", "aaaaaaaabbbb");

        private readonly List<IDisposable> _open = new List<IDisposable>();
        private Stopwatch _clock;

        private double Now => _clock.Elapsed.TotalSeconds;

        [SetUp]
        public void SetUp()
        {
            _clock = Stopwatch.StartNew();
            NetConditions.Current = null;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _open.Count - 1; i >= 0; i--) _open[i].Dispose();
            _open.Clear();
            NetConditions.Current = null;
        }

        private HostSession Host()
        {
            var host = new HostSession("Host", new HostOptions { UseTunnel = false, UseDirect = false, Version = Version }, () => Now);
            _open.Add(host);
            return host;
        }

        private ClientSession Join(HostSession host, string name, string secret = null, GameVersion? version = null)
        {
            JoinCode code = JoinCode.ForLan(IPAddress.Loopback, host.LocalPort, secret ?? host.Secret);
            var client = new ClientSession(name, code, version ?? Version, () => Now);
            _open.Add(client);
            return client;
        }

        private void Run(Func<bool> until, double seconds, params CoopSession[] sessions)
        {
            double end = Now + seconds;
            while (!until() && Now < end)
            {
                foreach (CoopSession session in sessions) session.Tick();
                Thread.Sleep(2);
            }
        }

        [Test]
        public void AGuestWithTheCode_IsLetIn_AndEveryoneSeesTheList()
        {
            HostSession host = Host();
            ClientSession guest = Join(host, "  <b>Ania</b>\n");
            Run(() => guest.Members.Count == 2, 5, host, guest);
            Assert.AreEqual(2, host.Members.Count);
            Assert.AreEqual("bAnia/b", host.Members[1].Name, "markup must not reach the screen");
            Assert.AreEqual(1, guest.LocalId);
            Assert.IsTrue(guest.Members[1].IsLocal);
            Assert.AreEqual("Host", guest.Members[0].Name);
        }

        [Test]
        public void AWrongSecret_IsToldSo()
        {
            HostSession host = Host();
            ClientSession guest = Join(host, "Ania", "0000000000");
            Run(() => guest.Ended != Refusal.None, 5, host, guest);
            Assert.AreEqual(Refusal.WrongSecret, guest.Ended);
            Assert.AreEqual(1, host.Members.Count);
        }

        [Test]
        public void AnotherVersion_IsToldBothVersions()
        {
            HostSession host = Host();
            ClientSession guest = Join(host, "Ania", null, new GameVersion(GameVersion.Protocol, "0.8", "ccccccccdddd"));
            Run(() => guest.Ended != Refusal.None, 5, host, guest);
            Assert.AreEqual(Refusal.WrongVersion, guest.Ended);
            StringAssert.Contains("0.8", guest.EndedDetail);
            StringAssert.Contains("0.9", guest.EndedDetail);
        }

        [Test]
        public void TheFifthPerson_FindsTheGameFull()
        {
            HostSession host = Host();
            var guests = new[] { Join(host, "A"), Join(host, "B"), Join(host, "C") };
            Run(() => host.Members.Count == 4, 8, host, guests[0], guests[1], guests[2]);
            Assert.AreEqual(4, host.Members.Count);
            ClientSession late = Join(host, "D");
            Run(() => late.Ended != Refusal.None, 5, host, guests[0], guests[1], guests[2], late);
            Assert.AreEqual(Refusal.Full, late.Ended);
            Assert.AreEqual(4, host.Members.Count);
        }

        [Test]
        public void WhenTheHostLeaves_TheGuestIsToldAtOnce()
        {
            HostSession host = Host();
            ClientSession guest = Join(host, "Ania");
            Run(() => guest.Members.Count == 2, 5, host, guest);
            host.Dispose();
            Run(() => guest.Ended != Refusal.None, 3, guest);
            Assert.AreEqual(Refusal.HostLeft, guest.Ended);
        }

        [Test]
        public void WhenAGuestLeaves_TheHostForgetsThem_AndTheirPlaceIsFree()
        {
            HostSession host = Host();
            ClientSession guest = Join(host, "Ania");
            Run(() => guest.Members.Count == 2, 5, host, guest);
            byte gone = 255;
            host.Departed += id => gone = id;
            guest.Dispose();
            Run(() => gone != 255, 5, host);
            Assert.AreEqual(1, gone);
            ClientSession next = Join(host, "Ola");
            Run(() => next.Members.Count == 2, 5, host, next);
            Assert.AreEqual(1, next.LocalId);
        }

        [Test]
        public void ABrokenLine_ComesBackByItself_AndNothingIsLostOrDoubled()
        {
            HostSession host = Host();
            ClientSession guest = Join(host, "Ania");
            Run(() => guest.Members.Count == 2, 5, host, guest);
            var got = new List<int>();
            guest.On(MessageKind.World, (_, reader) => got.Add(reader.Int()));
            var writer = new NetWriter();
            for (int i = 0; i < 100; i++)
            {
                host.SendAll(writer.Clear().Byte((byte)MessageKind.World).Int(i).ToArray());
                if (i == 40) guest.Channel.Close("test: the line breaks");
                guest.Tick();
                host.Tick();
            }

            Run(() => got.Count >= 100, 12, host, guest);
            Assert.AreEqual(Refusal.None, guest.Ended);
            Assert.AreEqual(100, got.Count);
            for (int i = 0; i < 100; i++) Assert.AreEqual(i, got[i]);
            Assert.AreEqual(2, host.Members.Count, "the same member came back");
        }

        [Test]
        public void GarbageFromAGuest_RemovesOnlyThatGuest()
        {
            HostSession host = Host();
            ClientSession bad = Join(host, "Zły");
            Run(() => bad.Members.Count == 2, 5, host, bad);
            ClientSession good = Join(host, "Ania");
            Run(() => good.Members.Count == 3, 5, host, bad, good);
            host.On(MessageKind.PlayerState, (_, reader) => reader.Vector());
            LogAssert.Expect(LogType.Warning, new Regex("Malformed message from member 1"));
            bad.SendAll(new byte[] { (byte)MessageKind.PlayerState, 1, 2 });
            Run(() => bad.Ended != Refusal.None, 5, host, bad, good);
            Assert.AreEqual(Refusal.Removed, bad.Ended);
            Assert.AreEqual(Refusal.None, good.Ended);
            Assert.AreEqual(2, host.Members.Count);
        }

        [Test]
        public void OnABadLine_TheClocksStillAgree()
        {
            NetConditions.Current = new NetConditions(0.075, 0.02, 0.15);
            HostSession host = Host();
            ClientSession guest = Join(host, "Ania");
            Run(() => guest.Members.Count == 2, 8, host, guest);
            Run(() => false, 4, host, guest);
            Assert.AreEqual(0.15, guest.Channel.RoundTrip, 0.06);
            Assert.AreEqual(host.HostTime, guest.HostTime, 0.06);
        }

        [Test]
        public void AStrangerWhoSaysNothingUseful_GetsNothing()
        {
            HostSession host = Host();
            using (var web = new System.Net.Sockets.TcpClient("127.0.0.1", host.LocalPort))
            {
                byte[] ask = System.Text.Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: x\r\n\r\n");
                web.GetStream().Write(ask, 0, ask.Length);
                var buffer = new byte[512];
                web.GetStream().ReadTimeout = 3000;
                int count = web.GetStream().Read(buffer, 0, buffer.Length);
                StringAssert.StartsWith("HTTP/1.1 404", System.Text.Encoding.ASCII.GetString(buffer, 0, count));
            }

            Assert.AreEqual(1, host.Members.Count);
        }
    }
}
