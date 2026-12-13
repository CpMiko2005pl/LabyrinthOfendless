using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Net.Session;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Game
{
    /// <summary>Everything the shared game keeps in step, from the lobby to the last goodbye.</summary>
    internal sealed class CoopGame
    {
        private readonly List<ICoopSystem> _systems = new List<ICoopSystem>();
        private readonly List<byte> _present = new List<byte>();
        private readonly RunSync _run;

        public CoopGame(CoopService service, CoopSession session)
        {
            Service = service;
            Session = session;
            _run = new RunSync(this);
            Players = new PlayerSync(this);
            _systems.Add(_run);
            _systems.Add(Players);
        }

        public CoopService Service { get; }

        public CoopSession Session { get; }

        public PlayerSync Players { get; }

        public RunSync Run => _run;

        public NetWriter Writer { get; } = new NetWriter();

        public bool IsHost => Session.IsHost;

        public byte LocalId => Session.LocalId;

        public void AnnounceStart(int seed) => _run.AnnounceStart(seed);

        /// <summary>Starts a message of a kind in the shared buffer.</summary>
        public NetWriter Begin(MessageKind kind) => Writer.Clear().Byte((byte)kind);

        public bool IsMember(byte id)
        {
            foreach (CoopMember member in Session.Members) if (member.Id == id) return true;
            return false;
        }

        public string NameOf(byte id)
        {
            foreach (CoopMember member in Session.Members) if (member.Id == id) return member.Name;
            return string.Empty;
        }

        /// <summary>Host: the member's world stands and matches.</summary>
        public void MemberReady(byte id)
        {
            foreach (ICoopSystem system in _systems) system.OnMemberReady(id);
        }

        public void Tick()
        {
            WatchMembers();
            for (int i = 0; i < _systems.Count; i++) _systems[i].Tick(Time.unscaledDeltaTime);
        }

        public void LateTick()
        {
            for (int i = 0; i < _systems.Count; i++) _systems[i].LateTick(Time.unscaledDeltaTime);
        }

        public void Dispose()
        {
            for (int i = _systems.Count - 1; i >= 0; i--) _systems[i].Dispose();
        }

        // Host and clients alike notice who has gone by the members list.
        private void WatchMembers()
        {
            for (int i = _present.Count - 1; i >= 0; i--)
            {
                byte id = _present[i];
                if (IsMember(id)) continue;
                _present.RemoveAt(i);
                foreach (ICoopSystem system in _systems) system.OnMemberGone(id);
            }

            foreach (CoopMember member in Session.Members)
            {
                if (!_present.Contains(member.Id)) _present.Add(member.Id);
            }
        }
    }
}
