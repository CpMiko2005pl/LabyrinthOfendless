using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Net.Transport;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>
    /// The shared game on a joined player's computer: finds the host behind the code, proves
    /// the invitation, moves to a quicker route when there is one and comes back by itself
    /// after a short break in the line.
    /// </summary>
    internal sealed class ClientSession : CoopSession
    {
        public const int MaxRoutes = 6;

        private const double FindSeconds = 12d;
        private const double GreetingSeconds = 10d;
        private const double GiveUpSeconds = 30d;
        private const double RetrySeconds = 1.5d;

        // One try to open a line and introduce ourselves on it.
        private sealed class Attempt
        {
            public Task<NetLink> Opening;
            public NetLink Link;
            public double Since;
            public bool Greeted;
        }

        private readonly JoinCode _code;
        private readonly string _name;
        private readonly GameVersion _version;
        private readonly PeerChannel _channel;
        private readonly List<CoopMember> _members = new List<CoopMember>();
        private readonly List<Attempt> _side = new List<Attempt>();
        private readonly NetWriter _writer = new NetWriter();
        private readonly double _started;
        private Attempt _main;
        private double _retryAt;
        private byte[] _key;
        private byte _id;

        public ClientSession(string name, JoinCode code, GameVersion version, Func<double> clock) : base(clock)
        {
            _name = CleanName(name);
            _code = code;
            _version = version;
            _channel = new PeerChannel(clock);
            _started = clock();
        }

        public override bool IsHost => false;

        public override byte LocalId => _id;

        public override double HostTime => Clock() + _channel.ClockOffset;

        public override IReadOnlyList<CoopMember> Members => _members;

        public bool IsWelcome => _key != null;

        /// <summary>The line is down and being looked for again.</summary>
        public bool IsReconnecting => IsWelcome && !_channel.IsConnected;

        public PeerChannel Channel => _channel;

        public override void Tick()
        {
            if (Ended != Refusal.None) return;
            double now = Clock();
            if (IsWelcome)
            {
                Listen();
                if (Ended != Refusal.None) return;
                TickSideRoutes(now);
                if (_channel.LostSeconds > GiveUpSeconds)
                {
                    End(Refusal.ConnectionLost);
                    return;
                }
            }
            else if (now - _started > FindSeconds + GreetingSeconds)
            {
                End(Refusal.NotFound);
                return;
            }

            if (_channel.IsConnected)
            {
                return;
            }

            if (_main == null)
            {
                if (now < _retryAt) return;
                _main = Start(_code.Address, _code.IsLan ? "direct" : "tunnel", 8000);
            }

            if (!Advance(_main, now))
            {
                _main = null;
                _retryAt = now + RetrySeconds;
                if (!IsWelcome && Ended == Refusal.None && now - _started > FindSeconds) End(Application.internetReachability == NetworkReachability.NotReachable && !_code.IsLan ? Refusal.NoInternet : Refusal.NotFound);
            }
            else if (_channel.IsConnected)
            {
                _main = null;
            }
        }

        public override void Send(byte to, byte[] message) => _channel.Send(message);

        public override void SendAll(byte[] message, byte except = byte.MaxValue) => _channel.Send(message);

        public override void SendLatest(byte[] message, int key, byte except = byte.MaxValue) => _channel.SendLatest(message, key);

        public override void Dispose()
        {
            if (_channel.IsConnected)
            {
                _channel.Send(_writer.Clear().Byte((byte)MessageKind.Goodbye).Byte(0).ToArray());
                _channel.Close("left", true);
            }

            if (_main != null) Abandon(_main);
            foreach (Attempt attempt in _side) Abandon(attempt);
            _side.Clear();
        }

        private void End(Refusal reason, string detail = null)
        {
            Ended = reason;
            EndedDetail = detail;
            _channel.Close("ended: " + reason);
            RaiseChanged();
        }

        private Attempt Start(Uri address, string route, int timeout)
        {
            return new Attempt { Opening = ClientLink.Open(address, route, timeout), Since = Clock() };
        }

        private static void Abandon(Attempt attempt)
        {
            attempt.Link?.Close("abandoned");
            if (attempt.Link == null)
            {
                attempt.Opening.ContinueWith(t =>
                {
                    if (t.Status == TaskStatus.RanToCompletion) t.Result.Close("abandoned");
                    else _ = t.Exception;
                });
            }
        }

        // False when this attempt is over without a line.
        private bool Advance(Attempt attempt, double now)
        {
            if (attempt.Link == null)
            {
                if (!attempt.Opening.IsCompleted) return true;
                if (attempt.Opening.Status != TaskStatus.RanToCompletion)
                {
                    _ = attempt.Opening.Exception;
                    return false;
                }

                attempt.Link = attempt.Opening.Result;
                attempt.Since = now;
            }

            while (attempt.Link.TryReceive(out byte[] message))
            {
                try
                {
                    if (Greet(attempt, new NetReader(message))) return true;
                }
                catch (NetFormatException)
                {
                    attempt.Link.Close("malformed greeting");
                }

                if (Ended != Refusal.None) return false;
            }

            if (!attempt.Link.IsOpen) return false;
            if (now - attempt.Since <= GreetingSeconds) return true;
            attempt.Link.Close("no greeting");
            return false;
        }

        // True when the line now carries the game.
        private bool Greet(Attempt attempt, NetReader reader)
        {
            switch ((Greeting)reader.Byte())
            {
                case Greeting.Question:
                    if (attempt.Greeted) throw new NetFormatException("Asked twice.");
                    attempt.Greeted = true;
                    byte[] question = reader.Raw(NetProof.QuestionLength);
                    _writer.Clear();
                    if (IsWelcome)
                    {
                        _writer.Byte((byte)Greeting.Return).Byte(_id).Raw(NetProof.Answer(_key, question), 0, NetProof.AnswerLength);
                    }
                    else
                    {
                        _version.Write(_writer.Byte((byte)Greeting.Hello));
                        _writer.Raw(NetProof.Answer(_code.Secret, question), 0, NetProof.AnswerLength).Text(_name);
                    }

                    attempt.Link.Send(_writer.ToArray());
                    return false;
                case Greeting.Welcome:
                    byte id = reader.Byte();
                    if (!IsWelcome)
                    {
                        _id = id;
                        _key = reader.Raw(32);
                        RaiseChanged();
                    }

                    _channel.Attach(attempt.Link);
                    Debug.Log($"[Coop] Connected as member {_id} through {attempt.Link.Route}.");
                    return true;
                case Greeting.Refused:
                    var reason = (Refusal)reader.Byte();
                    GameVersion theirs = GameVersion.Read(reader);
                    attempt.Link.Close("refused");
                    End(reason, reason == Refusal.WrongVersion ? RefusalText.Versions(_version, theirs) : null);
                    return false;
                default:
                    throw new NetFormatException("Unknown greeting.");
            }
        }

        private void TickSideRoutes(double now)
        {
            for (int i = _side.Count - 1; i >= 0; i--)
            {
                Attempt attempt = _side[i];
                int lines = _channel.LineCount;
                if (!Advance(attempt, now) || _channel.LineCount > lines) _side.RemoveAt(i);
            }
        }

        private void Listen()
        {
            try
            {
                while (Ended == Refusal.None && _channel.TryReceive(out byte[] message))
                {
                    switch (message.Length > 0 ? (MessageKind)message[0] : 0)
                    {
                        case MessageKind.Members:
                            ReadMembers(new NetReader(message, 1));
                            break;
                        case MessageKind.Routes:
                            ReadRoutes(new NetReader(message, 1));
                            break;
                        case MessageKind.Goodbye:
                            End((Refusal)new NetReader(message, 1).Byte());
                            break;
                        default:
                            Dispatch(0, message);
                            break;
                    }
                }
            }
            catch (NetFormatException exception)
            {
                Debug.LogWarning("[Coop] Malformed message from the host: " + exception.Message);
                End(Refusal.ConnectionLost);
            }
        }

        private void ReadMembers(NetReader reader)
        {
            int count = reader.Byte();
            if (count > WorldPlayers.MaxPlayers) throw new NetFormatException("Too many members.");
            _members.Clear();
            for (int i = 0; i < count; i++)
            {
                byte id = reader.Byte();
                string name = CleanName(reader.Text());
                _members.Add(new CoopMember(id, name, id == _id, reader.Short()));
            }

            RaiseChanged();
        }

        // Each address gets one try in the background; the channel itself picks the quickest line.
        private void ReadRoutes(NetReader reader)
        {
            int count = reader.Byte();
            if (count > MaxRoutes || _side.Count > 0) return;
            for (int i = 0; i < count; i++)
            {
                var address = new IPAddress(reader.Raw(4));
                int port = reader.UShort();
                if (port >= 1024) _side.Add(Start(new Uri($"ws://{address}:{port}/"), "direct", 4000));
            }
        }
    }
}
