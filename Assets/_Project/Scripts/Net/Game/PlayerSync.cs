using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Net.Session;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>
    /// Players see each other: each computer says how its player stands twenty times a second,
    /// the host checks it and passes it on, and everyone shows the others a moment in the past,
    /// moving smoothly. Shots, reloads and blows travel as events of their own.
    /// </summary>
    internal sealed class PlayerSync : ICoopSystem
    {
        public const double Interval = 0.05d;

        private const int StateKey = 10;
        private const int PlayersKey = 11;
        private const byte ActPutBack = 0;

        public enum Act : byte
        {
            PutBack = ActPutBack,
            Shot,
            DryShot,
            Reload,
            Blow
        }

        private sealed class Friend
        {
            public readonly PoseTrack Track = new PoseTrack();
            public readonly PlaybackClock Clock = new PlaybackClock(Interval);
            public readonly MovementGuard Guard = new MovementGuard();
            public PlayerPose Newest;
            public bool HasPose;
            public double PutBackAt;
            public PlayerCharacter Body;
            public FriendBody Look;
        }

        private readonly CoopGame _game;
        private readonly Dictionary<byte, Friend> _friends = new Dictionary<byte, Friend>();
        private readonly Func<NetPosition, Vector3> _toScene = place => place.ToScene();
        private readonly Func<Vector3, NetPosition> _toNet = scene => NetPosition.FromScene(scene);
        private double _nextSend;
        private PlayerCharacter _local;
        private PlayerSupplies _supplies;
        private PistolController _pistol;

        public PlayerSync(CoopGame game)
        {
            _game = game;
            game.Session.On(MessageKind.PlayerState, OnPlayerState);
            game.Session.On(MessageKind.Players, OnPlayers);
            game.Session.On(MessageKind.PlayerAct, OnPlayerAct);
        }

        /// <summary>Raised when a friend's body appears on this computer.</summary>
        public event Action<byte, PlayerCharacter> BodyAppeared;

        /// <summary>How far in the past friends are shown, for the trial's report.</summary>
        public double LongestDelay
        {
            get
            {
                double longest = 0d;
                foreach (Friend friend in _friends.Values) longest = Math.Max(longest, friend.Clock.Delay);
                return longest;
            }
        }

        public int Bodies
        {
            get
            {
                int count = 0;
                foreach (Friend friend in _friends.Values) count += friend.Body != null ? 1 : 0;
                return count;
            }
        }

        public PlayerCharacter BodyOf(byte id)
        {
            if (id == _game.LocalId) return PlayerCharacter.Instance;
            return _friends.TryGetValue(id, out Friend friend) ? friend.Body : null;
        }

        public FriendBody LookOf(byte id) => _friends.TryGetValue(id, out Friend friend) ? friend.Look : null;

        /// <summary>Host: the next pose may be anywhere, because the host has just moved the player there.</summary>
        public void Trust(byte id)
        {
            if (_friends.TryGetValue(id, out Friend friend)) friend.Guard.Reset();
        }

        public void Tick(float deltaTime)
        {
            if (!_game.Run.IsInWorld)
            {
                RemoveBodies();
                return;
            }

            WatchLocalPlayer();
            double hostNow = _game.Session.HostTime;
            foreach (KeyValuePair<byte, Friend> entry in _friends) Move(entry.Key, entry.Value, hostNow, deltaTime);
        }

        public void LateTick(float deltaTime)
        {
            if (!_game.Run.IsInWorld || _local == null) return;
            double now = _game.Session.Clock();
            if (now < _nextSend) return;
            _nextSend = Math.Max(_nextSend + Interval, now);
            PlayerPose mine = ReadLocal();
            if (!_game.IsHost)
            {
                mine.Write(_game.Begin(MessageKind.PlayerState));
                _game.Session.SendLatest(_game.Writer.ToArray(), StateKey);
                return;
            }

            byte count = 1;
            foreach (Friend friend in _friends.Values) count += friend.HasPose ? (byte)1 : (byte)0;
            _game.Begin(MessageKind.Players).Byte(count).Byte(0);
            mine.Write(_game.Writer);
            foreach (KeyValuePair<byte, Friend> entry in _friends)
            {
                if (!entry.Value.HasPose) continue;
                _game.Writer.Byte(entry.Key);
                entry.Value.Newest.Write(_game.Writer);
            }

            _game.Session.SendLatest(_game.Writer.ToArray(), PlayersKey);
        }

        public void OnMemberReady(byte id)
        {
        }

        public void OnMemberGone(byte id)
        {
            if (!_friends.TryGetValue(id, out Friend friend)) return;
            if (friend.Body != null) UnityEngine.Object.Destroy(friend.Body.gameObject);
            _friends.Remove(id);
        }

        public void Dispose()
        {
            RemoveBodies();
            _friends.Clear();
            Unwatch();
        }

        // ---- Sending ----

        private void WatchLocalPlayer()
        {
            if (_local == PlayerCharacter.Instance) return;
            Unwatch();
            _local = PlayerCharacter.Instance;
            if (_local == null) return;
            _supplies = _local.GetComponent<PlayerSupplies>();
            _pistol = _local.GetComponent<PistolController>();
            if (_pistol == null) return;
            _pistol.Fired += OnFired;
            _pistol.DryFired += OnDryFired;
            _pistol.ReloadStarted += OnReload;
            _pistol.MeleeSwung += OnBlow;
        }

        private void Unwatch()
        {
            if (_pistol != null)
            {
                _pistol.Fired -= OnFired;
                _pistol.DryFired -= OnDryFired;
                _pistol.ReloadStarted -= OnReload;
                _pistol.MeleeSwung -= OnBlow;
            }

            _local = null;
            _pistol = null;
            _supplies = null;
        }

        private PlayerPose ReadLocal()
        {
            FirstPersonMotor motor = _local.Motor;
            PlayerPoseFlags flags = PlayerPoseFlags.None;
            if (motor.IsSprinting) flags |= PlayerPoseFlags.Sprinting;
            if (motor.IsCrouching) flags |= PlayerPoseFlags.Crouching;
            if (!motor.IsGrounded) flags |= PlayerPoseFlags.Airborne;
            if (_supplies != null && _supplies.Bag.Lamp.IsOn) flags |= PlayerPoseFlags.Lamp;
            if (_pistol != null && _pistol.IsAiming) flags |= PlayerPoseFlags.Aiming;
            return new PlayerPose
            {
                Time = _game.Session.HostTime,
                Position = NetPosition.FromScene(_local.transform.position),
                Yaw = _local.transform.eulerAngles.y,
                Pitch = _local.Look.Pitch,
                Velocity = motor.Velocity,
                Flags = flags
            };
        }

        private void OnFired(ShotResult shot)
        {
            Vector3 end = shot.HitSomething ? shot.Point : shot.Origin + shot.Direction * 60f;
            SendAct(Act.Shot, NetPosition.FromScene(end));
        }

        private void OnDryFired() => SendAct(Act.DryShot, default);

        private void OnReload() => SendAct(Act.Reload, default);

        private void OnBlow() => SendAct(Act.Blow, default);

        private void SendAct(Act act, NetPosition place)
        {
            _game.Begin(MessageKind.PlayerAct).Byte(_game.LocalId).Byte((byte)act);
            place.Write(_game.Writer);
            _game.Session.SendAll(_game.Writer.ToArray());
        }

        // ---- Receiving ----

        private void OnPlayerState(byte from, NetReader reader)
        {
            if (!_game.IsHost) return;
            PlayerPose pose = PlayerPose.Read(reader);
            double hostNow = _game.Session.HostTime;
            // The guest's idea of the host's clock may be a little off, but never by seconds.
            pose.Time = Math.Max(hostNow - 3d, Math.Min(hostNow + 0.25d, pose.Time));
            Friend friend = FriendOf(from);
            if (!_game.Run.IsInWorld) return;
            if (!friend.Guard.Accept(pose, _toScene))
            {
                PutBack(from, friend);
                return;
            }

            Receive(friend, pose, hostNow);
        }

        private void PutBack(byte id, Friend friend)
        {
            double now = _game.Session.Clock();
            if (now < friend.PutBackAt) return;
            friend.PutBackAt = now + 1d;
            Debug.Log($"[Coop] Member {id} moved too far at once; put back.");
            _game.Begin(MessageKind.PlayerAct).Byte(id).Byte((byte)Act.PutBack);
            friend.Guard.Place.Write(_game.Writer);
            _game.Session.Send(id, _game.Writer.ToArray());
        }

        private void OnPlayers(byte from, NetReader reader)
        {
            if (_game.IsHost) return;
            int count = reader.Byte();
            if (count > WorldPlayers.MaxPlayers) throw new NetFormatException("Too many players.");
            double hostNow = _game.Session.HostTime;
            for (int i = 0; i < count; i++)
            {
                byte id = reader.Byte();
                PlayerPose pose = PlayerPose.Read(reader);
                if (id != _game.LocalId && _game.IsMember(id)) Receive(FriendOf(id), pose, hostNow);
            }
        }

        private static void Receive(Friend friend, in PlayerPose pose, double hostNow)
        {
            if (!friend.Track.Add(pose)) return;
            friend.Newest = pose;
            friend.HasPose = true;
            friend.Clock.Arrived(pose.Time, hostNow);
        }

        private void OnPlayerAct(byte from, NetReader reader)
        {
            byte id = reader.Byte();
            byte act = reader.Byte();
            if (act > (byte)Act.Blow) throw new NetFormatException("Unknown act.");
            NetPosition place = NetPosition.Read(reader);
            if (_game.IsHost)
            {
                // A guest speaks only for themselves.
                if (id != from || act == ActPutBack) throw new NetFormatException("Act for somebody else.");
                _game.Begin(MessageKind.PlayerAct).Byte(id).Byte(act);
                place.Write(_game.Writer);
                _game.Session.SendAll(_game.Writer.ToArray(), from);
            }
            else if (id == _game.LocalId)
            {
                if (act == ActPutBack && _local != null) _local.Motor.Teleport(place.ToScene(), _local.transform.rotation);
                return;
            }

            if (_friends.TryGetValue(id, out Friend friend) && friend.Look != null) friend.Look.Show((Act)act, place.ToScene());
        }

        // ---- Bodies ----

        private Friend FriendOf(byte id)
        {
            if (!_friends.TryGetValue(id, out Friend friend)) _friends[id] = friend = new Friend();
            return friend;
        }

        private void Move(byte id, Friend friend, double hostNow, float deltaTime)
        {
            friend.Clock.Advance(hostNow, deltaTime);
            if (!friend.Track.Sample(friend.Clock.Time, deltaTime, _toScene, _toNet, out PlayerPose pose, out Vector3 feet)) return;
            if (friend.Body == null)
            {
                friend.Body = PlayerCharacter.SpawnRemote(feet, Quaternion.Euler(0f, pose.Yaw, 0f), id);
                friend.Look = FriendBody.Dress(friend.Body, id, _game.NameOf(id));
                // Friends walk through each other: a corridor one person wide must not trap anyone.
                if (_local != null) Physics.IgnoreCollision(_local.GetComponent<CharacterController>(), friend.Body.GetComponent<CharacterController>());
                BodyAppeared?.Invoke(id, friend.Body);
            }

            friend.Body.ApplyRemotePose(feet, pose.Yaw, pose.Pitch, pose.Velocity, pose.Has(PlayerPoseFlags.Sprinting), pose.Has(PlayerPoseFlags.Crouching));
            friend.Look.Follow(pose, deltaTime);
        }

        private void RemoveBodies()
        {
            foreach (Friend friend in _friends.Values)
            {
                if (friend.Body != null) UnityEngine.Object.Destroy(friend.Body.gameObject);
                friend.Body = null;
                friend.Look = null;
            }
        }
    }
}
