using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Net.Transport;
using LabyrinthOfEndless.Net.Tunnel;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>
    /// The shared game on the host's computer: opens the way in, lets in whoever holds the code
    /// and plays the same version, and talks to up to three others.
    /// </summary>
    internal sealed class HostSession : CoopSession
    {
        private const double GreetingSeconds = 8d;
        private const double ReturnSeconds = 30d;

        private sealed class Stranger
        {
            public NetLink Link;
            public byte[] Question;
            public double Since;
        }

        private sealed class Guest
        {
            public byte Id;
            public string Name;
            public byte[] Key;
            public PeerChannel Channel;
        }

        private readonly HostOptions _options;
        private readonly List<LinkListener> _listeners = new List<LinkListener>();
        private readonly List<Stranger> _strangers = new List<Stranger>();
        private readonly List<Guest> _guests = new List<Guest>();
        private readonly List<CoopMember> _members = new List<CoopMember>();
        private readonly List<IPEndPoint> _routes = new List<IPEndPoint>();
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private readonly NetWriter _writer = new NetWriter();
        private readonly string _name;
        private readonly string _secret = JoinCode.NewSecret();

        private TunnelProgram _program;
        private Task _fetching;
        private Task<QuickTunnel> _opening;
        private QuickTunnel _tunnel;
        private Task<PortMapping> _mapping;
        private PortMapping _mapped;
        private LinkListener _directListener;
        private double _nextMembers;

        public HostSession(string name, HostOptions options, Func<double> clock) : base(clock)
        {
            _name = CleanName(name);
            _options = options;
            var inner = LinkListener.Open(true, "tunnel");
            _listeners.Add(inner);
            LocalPort = inner.Port;
            if (options.UseDirect) OpenDirect();
            if (options.UseTunnel)
            {
                _program = new TunnelProgram(options.Folder);
                _fetching = _program.Ensure(_cancel.Token);
            }

            RefreshMembers();
        }

        /// <summary>Raised for a member who has just been let in, after the members list went out.</summary>
        public event Action<byte> Arrived;

        /// <summary>Raised for a member who is gone for good.</summary>
        public event Action<byte> Departed;

        public override bool IsHost => true;

        public override byte LocalId => 0;

        public override double HostTime => Clock();

        public override IReadOnlyList<CoopMember> Members => _members;

        public JoinCode Code { get; private set; }

        public string Secret => _secret;

        /// <summary>The port on this computer only, behind the tunnel.</summary>
        public int LocalPort { get; }

        public int TunnelProcessId => _tunnel?.ProcessId ?? 0;

        /// <summary>What the host should read while waiting.</summary>
        public string Notice { get; private set; } = string.Empty;

        public override void Tick()
        {
            WatchTunnel();
            WatchMapping();
            Welcome();
            Listen();
            if (Clock() >= _nextMembers)
            {
                _nextMembers = Clock() + 2d;
                RefreshMembers();
                SendMembers();
            }
        }

        public override void Send(byte to, byte[] message)
        {
            foreach (Guest guest in _guests)
            {
                if (guest.Id == to) guest.Channel.Send(message);
            }
        }

        public override void SendAll(byte[] message, byte except = byte.MaxValue)
        {
            foreach (Guest guest in _guests)
            {
                if (guest.Id != except) guest.Channel.Send(message);
            }
        }

        public override void SendLatest(byte[] message, int key, byte except = byte.MaxValue)
        {
            foreach (Guest guest in _guests)
            {
                if (guest.Id != except) guest.Channel.SendLatest(message, key);
            }
        }

        /// <summary>Ends one member's game with a reason they can read.</summary>
        public void Remove(byte id, Refusal reason)
        {
            Guest guest = Find(id);
            if (guest == null) return;
            guest.Channel.Send(_writer.Clear().Byte((byte)MessageKind.Goodbye).Byte((byte)reason).ToArray());
            guest.Channel.Close("removed", true);
            Drop(guest);
        }

        /// <summary>Bytes sent to all guests so far, for the cost measurement.</summary>
        public long BytesOut
        {
            get
            {
                long sum = 0;
                foreach (Guest guest in _guests) sum += guest.Channel.BytesOut;
                return sum;
            }
        }

        public override void Dispose()
        {
            _cancel.Cancel();
            byte[] goodbye = _writer.Clear().Byte((byte)MessageKind.Goodbye).Byte((byte)Refusal.HostLeft).ToArray();
            bool any = _guests.Count > 0;
            foreach (Guest guest in _guests) guest.Channel.Send(goodbye);
            // The goodbye still has to cross the tunnel before the tunnel goes.
            if (any) Thread.Sleep(250);
            foreach (Guest guest in _guests) guest.Channel.Close("host left");
            _guests.Clear();
            foreach (Stranger stranger in _strangers) stranger.Link.Close("host left");
            _strangers.Clear();
            foreach (LinkListener listener in _listeners) listener.Dispose();
            _tunnel?.Dispose();
            // A tunnel still on its way up is ended by its own cancelled task or right here.
            _opening?.ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion && t.Result != _tunnel) t.Result.Dispose();
                else _ = t.Exception;
            });
            _mapped?.Dispose();
            if (_mapped == null) _mapping?.ContinueWith(t => t.Result?.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
        }

        private Guest Find(byte id)
        {
            foreach (Guest guest in _guests) if (guest.Id == id) return guest;
            return null;
        }

        private void OpenDirect()
        {
            try
            {
                _directListener = LinkListener.Open(false, "direct");
                _listeners.Add(_directListener);
                IPAddress[] local = PortMapping.LocalAddresses();
                foreach (IPAddress address in local) _routes.Add(new IPEndPoint(address, _directListener.Port));
                if (local.Length > 0 && _options.UseRouter) _mapping = PortMapping.Open(local[0], _directListener.Port);
            }
            catch (Exception exception)
            {
                Debug.Log("[Coop] No direct route: " + exception.Message);
            }
        }

        private void WatchTunnel()
        {
            if (!_options.UseTunnel) return;
            if (_fetching != null)
            {
                if (!_fetching.IsCompleted)
                {
                    float progress = _program.Progress;
                    Say(progress > 0f ? $"Pobieram program tunelu: {Mathf.FloorToInt(progress * 100f)}%" : "Otwieram grę…");
                    return;
                }

                bool failed = _fetching.IsFaulted || _fetching.IsCanceled;
                if (failed) Debug.LogWarning("[Coop] Tunnel program: " + _fetching.Exception?.GetBaseException().Message);
                _fetching = null;
                if (failed)
                {
                    FallBackToLan();
                    return;
                }

                OpenTunnel();
            }

            if (_opening != null)
            {
                if (!_opening.IsCompleted) return;
                Task<QuickTunnel> done = _opening;
                _opening = null;
                if (done.Status != TaskStatus.RanToCompletion)
                {
                    Debug.LogWarning("[Coop] Tunnel: " + done.Exception?.GetBaseException().Message);
                    FallBackToLan();
                    return;
                }

                _tunnel = done.Result;
                Code = JoinCode.ForTunnel(_tunnel.Label, _secret);
                Notice = string.Empty;
                RaiseChanged();
                return;
            }

            if (_tunnel != null && !_tunnel.IsRunning)
            {
                Debug.LogWarning("[Coop] The tunnel program stopped:\n" + _tunnel.LastLines);
                _tunnel.Dispose();
                _tunnel = null;
                Code = null;
                OpenTunnel();
                Say("Tunel się zamknął. Otwieram nowy, kod się zmieni.");
            }
        }

        private void OpenTunnel()
        {
            _opening = QuickTunnel.Open(_program.ExePath, _options.Folder, LocalPort, _cancel.Token);
            Say("Otwieram grę przez internet…");
        }

        // Without the internet the game still works between computers in one home.
        private void FallBackToLan()
        {
            if (_routes.Count == 0)
            {
                Ended = Refusal.TunnelFailed;
                RaiseChanged();
                return;
            }

            Code = JoinCode.ForLan(_routes[0].Address, _routes[0].Port, _secret);
            Say("Nie udało się otworzyć gry przez internet. Ten kod działa tylko w Twojej sieci domowej.");
        }

        private void WatchMapping()
        {
            if (_mapping == null || !_mapping.IsCompleted) return;
            _mapped = _mapping.Status == TaskStatus.RanToCompletion ? _mapping.Result : null;
            _mapping = null;
            if (_mapped == null) return;
            _routes.Add(new IPEndPoint(_mapped.PublicAddress, _mapped.Port));
            foreach (Guest guest in _guests) SendRoutes(guest);
        }

        private void Say(string notice)
        {
            if (Notice == notice) return;
            Notice = notice;
            RaiseChanged();
        }

        private void Welcome()
        {
            double now = Clock();
            foreach (LinkListener listener in _listeners)
            {
                while (listener.TryAccept(out NetLink link))
                {
                    var stranger = new Stranger { Link = link, Question = NetProof.Random(NetProof.QuestionLength), Since = now };
                    _strangers.Add(stranger);
                    link.Send(_writer.Clear().Byte((byte)Greeting.Question).Raw(stranger.Question, 0, stranger.Question.Length).ToArray());
                }
            }

            for (int i = _strangers.Count - 1; i >= 0; i--)
            {
                Stranger stranger = _strangers[i];
                bool done = !stranger.Link.IsOpen;
                if (!done && stranger.Link.TryReceive(out byte[] message))
                {
                    done = true;
                    try
                    {
                        Judge(stranger, new NetReader(message));
                    }
                    catch (NetFormatException)
                    {
                        stranger.Link.Close("malformed greeting");
                    }
                }
                else if (!done && now - stranger.Since > GreetingSeconds)
                {
                    stranger.Link.Close("no greeting");
                    done = true;
                }

                if (done) _strangers.RemoveAt(i);
            }
        }

        private void Judge(Stranger stranger, NetReader reader)
        {
            var kind = (Greeting)reader.Byte();
            if (kind == Greeting.Return)
            {
                Guest known = Find(reader.Byte());
                bool proved = known != null && NetProof.Same(reader.Raw(NetProof.AnswerLength), NetProof.Answer(known.Key, stranger.Question));
                if (!proved)
                {
                    Refuse(stranger.Link, Refusal.ConnectionLost);
                    return;
                }

                stranger.Link.Send(_writer.Clear().Byte((byte)Greeting.Welcome).Byte(known.Id).ToArray());
                known.Channel.Attach(stranger.Link);
                return;
            }

            if (kind != Greeting.Hello) throw new NetFormatException("Unknown greeting.");
            GameVersion version = GameVersion.Read(reader);
            bool knowsCode = NetProof.Same(reader.Raw(NetProof.AnswerLength), NetProof.Answer(_secret, stranger.Question));
            if (!knowsCode)
            {
                Refuse(stranger.Link, Refusal.WrongSecret);
                return;
            }

            if (!_options.Version.Matches(version))
            {
                Refuse(stranger.Link, Refusal.WrongVersion);
                return;
            }

            byte id = 1;
            while (Find(id) != null) id++;
            if (id >= WorldPlayers.MaxPlayers)
            {
                Refuse(stranger.Link, Refusal.Full);
                return;
            }

            var guest = new Guest { Id = id, Name = CleanName(reader.Text()), Key = NetProof.Random(32), Channel = new PeerChannel(Clock) };
            stranger.Link.Send(_writer.Clear().Byte((byte)Greeting.Welcome).Byte(id).Raw(guest.Key, 0, guest.Key.Length).ToArray());
            guest.Channel.Attach(stranger.Link);
            _guests.Add(guest);
            RefreshMembers();
            SendMembers();
            SendRoutes(guest);
            Arrived?.Invoke(id);
            RaiseChanged();
        }

        private void Refuse(NetLink link, Refusal reason)
        {
            _options.Version.Write(_writer.Clear().Byte((byte)Greeting.Refused).Byte((byte)reason));
            link.Send(_writer.ToArray());
            link.CloseAfterSending("refused: " + reason);
        }

        private void Listen()
        {
            for (int i = _guests.Count - 1; i >= 0; i--)
            {
                Guest guest = _guests[i];
                try
                {
                    while (guest.Channel.TryReceive(out byte[] message))
                    {
                        if (message.Length > 0 && message[0] == (byte)MessageKind.Goodbye)
                        {
                            guest.Channel.Close("left");
                            Drop(guest);
                            break;
                        }

                        Dispatch(guest.Id, message);
                        // A handler may have removed this very guest.
                        if (!_guests.Contains(guest)) break;
                    }
                }
                catch (NetFormatException exception)
                {
                    Debug.LogWarning($"[Coop] Malformed message from member {guest.Id}: {exception.Message}");
                    Remove(guest.Id, Refusal.Removed);
                    continue;
                }

                if (_guests.Contains(guest) && (guest.Channel.LostSeconds > ReturnSeconds || guest.Channel.IsHopeless))
                {
                    guest.Channel.Close("gone");
                    Drop(guest);
                }
            }
        }

        private void Drop(Guest guest)
        {
            if (!_guests.Remove(guest)) return;
            RefreshMembers();
            SendMembers();
            Departed?.Invoke(guest.Id);
            RaiseChanged();
        }

        private void RefreshMembers()
        {
            _members.Clear();
            _members.Add(new CoopMember(0, _name, true, -1));
            foreach (Guest guest in _guests)
            {
                double trip = guest.Channel.RoundTrip;
                _members.Add(new CoopMember(guest.Id, guest.Name, false, trip < 0d ? -1 : (int)Math.Round(trip * 1000d)));
            }
        }

        private void SendMembers()
        {
            if (_guests.Count == 0) return;
            _writer.Clear().Byte((byte)MessageKind.Members).Byte((byte)_members.Count);
            foreach (CoopMember member in _members) _writer.Byte(member.Id).Text(member.Name).Short((short)Mathf.Clamp(member.PingMilliseconds, -1, 9999));
            SendAll(_writer.ToArray());
        }

        private void SendRoutes(Guest guest)
        {
            if (_routes.Count == 0) return;
            int count = Math.Min(_routes.Count, ClientSession.MaxRoutes);
            _writer.Clear().Byte((byte)MessageKind.Routes).Byte((byte)count);
            // The router's address is last in the list and must not be cut off.
            for (int i = 0; i < count; i++)
            {
                IPEndPoint route = i == count - 1 ? _routes[_routes.Count - 1] : _routes[i];
                _writer.Raw(route.Address.GetAddressBytes(), 0, 4).UShort((ushort)route.Port);
            }

            guest.Channel.Send(_writer.ToArray());
        }
    }
}
