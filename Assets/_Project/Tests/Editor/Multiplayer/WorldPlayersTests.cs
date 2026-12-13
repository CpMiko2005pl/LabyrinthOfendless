using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using NUnit.Framework;
using UnityEngine;

namespace LabyrinthOfEndless.Tests.Editor.Multiplayer
{
    public sealed class WorldPlayersTests
    {
        private sealed class FakePlayer : IWorldPlayer
        {
            public FakePlayer(int id, bool local, Vector3 feet)
            {
                PlayerId = id;
                IsLocal = local;
                FeetPosition = feet;
                IsAlive = true;
            }

            public int PlayerId { get; }
            public bool IsLocal { get; }
            public bool IsAlive { get; set; }
            public Vector3 FeetPosition { get; set; }
            public Vector3 EyePosition => FeetPosition + Vector3.up * 1.6f;
            public Vector3 LookDirection => Vector3.forward;
        }

        [SetUp]
        public void SetUp() => WorldPlayers.Clear();

        [TearDown]
        public void TearDown() => WorldPlayers.Clear();

        private static FakePlayer[] Place(params Vector3[] feet)
        {
            var players = new FakePlayer[feet.Length];
            for (int i = 0; i < feet.Length; i++)
            {
                players[i] = new FakePlayer(i, i == 0, feet[i]);
                WorldPlayers.Register(players[i]);
            }

            return players;
        }

        [Test]
        public void OnePlayer_IsLocalNearestAndKeepsSinglePlayerLimits()
        {
            FakePlayer[] players = Place(new Vector3(5f, 0f, 5f));

            Assert.AreEqual(1, WorldPlayers.Count);
            Assert.IsFalse(WorldPlayers.IsMultiplayer);
            Assert.AreSame(players[0], WorldPlayers.Local);
            Assert.AreSame(players[0], WorldPlayers.Nearest(new Vector3(100f, 0f, -40f)));
            Assert.AreEqual(12, WorldPlayers.ScaleLimit(12, 5, 24), "one player must keep the single-player limit");
        }

        [Test]
        public void NobodyPlaying_ScaleLimitIsSinglePlayerAndNearestIsNull()
        {
            Assert.AreEqual(12, WorldPlayers.ScaleLimit(12, 5, 24));
            Assert.IsNull(WorldPlayers.Nearest(Vector3.zero));
            Assert.IsTrue(float.IsPositiveInfinity(WorldPlayers.NearestDistance(Vector3.zero)));
            Assert.IsNull(WorldPlayers.Local);
        }

        [Test]
        public void TwoPlayers_NearestFollowsWhoIsCloser()
        {
            FakePlayer[] players = Place(new Vector3(0f, 0f, 0f), new Vector3(200f, 0f, 0f));

            Assert.AreSame(players[0], WorldPlayers.Nearest(new Vector3(40f, 0f, 0f)));
            Assert.AreSame(players[1], WorldPlayers.Nearest(new Vector3(160f, 0f, 0f)));
            Assert.AreEqual(40f, WorldPlayers.NearestDistance(new Vector3(160f, 0f, 0f)), 1e-3f);
            Assert.IsTrue(WorldPlayers.AnyWithin(new Vector3(190f, 0f, 0f), 15f));
            Assert.IsFalse(WorldPlayers.AnyWithin(new Vector3(100f, 0f, 0f), 50f));
        }

        [Test]
        public void FourPlayers_WithinCollectsOnlyThoseInReach()
        {
            Place(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), new Vector3(0f, 0f, 30f), new Vector3(-500f, 0f, 0f));

            var near = new List<IWorldPlayer>();
            Assert.AreEqual(3, WorldPlayers.CollectWithin(Vector3.zero, 31f, near));
            Assert.AreEqual(3, near.Count);
            Assert.AreEqual(4, WorldPlayers.Count);
            Assert.AreEqual(500f, WorldPlayers.NearestPlanarDistance(new Vector3(-1000f, 9f, 0f)), 1e-3f);
        }

        [Test]
        public void DeadPlayers_AreSkippedUnlessAsked()
        {
            FakePlayer[] players = Place(new Vector3(0f, 0f, 0f), new Vector3(100f, 0f, 0f));
            players[0].IsAlive = false;

            Assert.AreSame(players[1], WorldPlayers.Nearest(new Vector3(1f, 0f, 0f)));
            Assert.AreSame(players[0], WorldPlayers.Nearest(new Vector3(1f, 0f, 0f), false));
            Assert.AreEqual(1, WorldPlayers.LivingCount);
        }

        [Test]
        public void EnemyLimit_GrowsWithPlayersUpToTheCeiling()
        {
            Assert.AreEqual(12, WorldPlayers.ScaleLimit(12, 5, 24, 1));
            Assert.AreEqual(17, WorldPlayers.ScaleLimit(12, 5, 24, 2));
            Assert.AreEqual(22, WorldPlayers.ScaleLimit(12, 5, 24, 3));
            Assert.AreEqual(24, WorldPlayers.ScaleLimit(12, 5, 24, 4));
        }

        [Test]
        public void JoinedAndLeft_AreRaisedOncePerPlayer()
        {
            int joined = 0;
            int left = 0;
            void OnJoined(IWorldPlayer _) => joined++;
            void OnLeft(IWorldPlayer _) => left++;
            WorldPlayers.Joined += OnJoined;
            WorldPlayers.Left += OnLeft;
            try
            {
                FakePlayer[] players = Place(Vector3.zero, Vector3.one);
                WorldPlayers.Register(players[0]);
                WorldPlayers.Unregister(players[1]);
                WorldPlayers.Unregister(players[1]);
                Assert.AreEqual(2, joined);
                Assert.AreEqual(1, left);
                Assert.AreSame(players[0], WorldPlayers.ById(0));
                Assert.IsNull(WorldPlayers.ById(1));
            }
            finally
            {
                WorldPlayers.Joined -= OnJoined;
                WorldPlayers.Left -= OnLeft;
            }
        }

        [Test]
        public void RemoteBodies_HaveNoCameraListenerOrInput_AndLeaveTheRegisters()
        {
            var bodies = new List<PlayerCharacter>();
            try
            {
                for (int id = 1; id <= 3; id++)
                {
                    bodies.Add(PlayerCharacter.SpawnRemote(new Vector3(id * 20f, 0f, 0f), Quaternion.identity, id));
                }

                Assert.AreEqual(3, PlayerCharacter.All.Count);
                Assert.AreEqual(3, WorldPlayers.Count);
                Assert.IsNull(PlayerCharacter.Instance, "a remote body must not become the local player");
                Assert.IsNull(WorldPlayers.Local);
                foreach (PlayerCharacter body in bodies)
                {
                    Assert.IsFalse(body.IsLocal);
                    Assert.IsNull(body.Camera);
                    Assert.IsNull(body.InputSource);
                    Assert.IsNull(body.GetComponentInChildren<Camera>());
                    Assert.IsNull(body.GetComponentInChildren<AudioListener>());
                    Assert.IsNotNull(body.GetComponent<CharacterController>(), "enemies hit the body's capsule");
                    Assert.IsTrue(body.IsAlive);
                }

                bodies[1].ApplyRemotePose(new Vector3(3f, 0f, 7f), 90f, 10f, new Vector3(5f, 0f, 0f), true, false);
                Assert.AreEqual(new Vector3(3f, 0f, 7f), bodies[1].FeetPosition);
                Assert.IsTrue(bodies[1].Motor.IsSprinting);
                Assert.AreSame(bodies[1], WorldPlayers.Nearest(new Vector3(3f, 0f, 9f)));
            }
            finally
            {
                foreach (PlayerCharacter body in bodies)
                {
                    if (body != null) body.DestroyNow();
                }
            }

            Assert.AreEqual(0, PlayerCharacter.All.Count);
            Assert.AreEqual(0, WorldPlayers.Count);
        }
    }
}
