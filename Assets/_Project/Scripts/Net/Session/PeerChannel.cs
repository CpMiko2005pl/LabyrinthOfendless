using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Net.Transport;

namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>
    /// The conversation with one other computer, whatever lines carry it. It may have two lines
    /// at once (the tunnel and a direct one) and uses the quicker; when a line breaks, what was
    /// not confirmed goes out again on the other one or on the next, so nothing that must
    /// arrive is lost or doubled. States that soon grow old are sent without that care.
    /// Used from the main thread only.
    /// </summary>
    public sealed class PeerChannel
    {
        private const byte FrameReliable = 1;
        private const byte FrameLatest = 2;
        private const byte FrameAck = 3;
        private const byte FramePing = 4;
        private const byte FramePong = 5;

        private const double PingInterval = 0.5d;
        private const double SilenceLimit = 8d;
        private const int MaxUnconfirmed = 20000;
        /// <summary>A line must be this much quicker (seconds there and back) before talk moves to it.</summary>
        private const double SwitchGain = 0.004d;

        private sealed class Line
        {
            public NetLink Link;
            public double RoundTrip = -1d;
            public double NextPing;
        }

        private readonly Func<double> _clock;
        private readonly List<Line> _lines = new List<Line>();
        private readonly Queue<KeyValuePair<uint, byte[]>> _unconfirmed = new Queue<KeyValuePair<uint, byte[]>>();
        private readonly NetWriter _writer = new NetWriter();
        private readonly Queue<byte[]> _ready = new Queue<byte[]>();
        private uint _lastSent;
        private uint _lastGot;
        private uint _lastAcked;
        private double _lostAt = -1d;
        private Line _active;

        public PeerChannel(Func<double> clock)
        {
            _clock = clock;
        }

        /// <summary>Seconds there and back on the line in use, smoothed; -1 until measured.</summary>
        public double RoundTrip => _active != null ? _active.RoundTrip : -1d;

        /// <summary>Other side's clock minus this one, in seconds. Meaningful once <see cref="RoundTrip"/> is known.</summary>
        public double ClockOffset { get; private set; }

        public string Route => _active?.Link.Route ?? "none";

        public bool IsConnected => _active != null;

        public int LineCount => _lines.Count;

        /// <summary>Seconds since the last line broke; 0 while connected.</summary>
        public double LostSeconds => _active != null || _lostAt < 0d ? 0d : _clock() - _lostAt;

        /// <summary>More was sent than the other side ever confirmed; it is beyond catching up.</summary>
        public bool IsHopeless => _unconfirmed.Count > MaxUnconfirmed;

        public long BytesOut { get; private set; }

        public void Attach(NetLink link)
        {
            link.MaxIncoming = Math.Max(link.MaxIncoming, 64 * 1024);
            _lines.Add(new Line { Link = link });
            if (_active == null) Use(_lines[_lines.Count - 1]);
        }

        /// <summary>Sends a message that must arrive, once and in order.</summary>
        public void Send(byte[] message)
        {
            _lastSent++;
            _unconfirmed.Enqueue(new KeyValuePair<uint, byte[]>(_lastSent, message));
            _active?.Link.Send(Reliable(_lastSent, message));
            BytesOut += message.Length + 5;
        }

        /// <summary>Sends a state that a newer one with the same key makes worthless. It may be lost.</summary>
        public void SendLatest(byte[] message, int key)
        {
            if (_active == null) return;
            _active.Link.Send(_writer.Clear().Byte(FrameLatest).Raw(message, 0, message.Length).ToArray(), key);
            BytesOut += message.Length + 1;
        }

        public bool TryReceive(out byte[] message)
        {
            if (_ready.Count == 0) Pump();
            if (_ready.Count == 0)
            {
                message = null;
                return false;
            }

            message = _ready.Dequeue();
            return true;
        }

        /// <summary>Reads the lines, keeps their times and moves to the best one. Throws on a malformed frame.</summary>
        public void Pump()
        {
            double now = _clock();
            for (int i = 0; i < _lines.Count; i++)
            {
                Line line = _lines[i];
                while (line.Link.TryReceive(out byte[] frame)) Handle(line, frame, now);
                if (line.Link.SilentSeconds > SilenceLimit) line.Link.Close("silent");
                if (!line.Link.IsOpen) continue;
                if (now < line.NextPing) continue;
                line.NextPing = now + PingInterval;
                line.Link.Send(_writer.Clear().Byte(FramePing).Double(now).ToArray());
            }

            for (int i = _lines.Count - 1; i >= 0; i--)
            {
                if (!_lines[i].Link.IsOpen) _lines.RemoveAt(i);
            }

            Choose(now);
            if (_lastGot != _lastAcked && _active != null)
            {
                _lastAcked = _lastGot;
                _active.Link.Send(_writer.Clear().Byte(FrameAck).UInt(_lastGot).ToArray(), -1);
            }
        }

        public void Close(string reason, bool afterSending = false)
        {
            foreach (Line line in _lines)
            {
                if (afterSending) line.Link.CloseAfterSending(reason);
                else line.Link.Close(reason);
            }

            _lines.Clear();
            _active = null;
        }

        private void Choose(double now)
        {
            Line best = null;
            foreach (Line line in _lines)
            {
                if (line.RoundTrip < 0d && line != _active) continue;
                if (best == null || best.RoundTrip < 0d || line.RoundTrip >= 0d && line.RoundTrip < best.RoundTrip) best = line;
            }

            if (best == null && _lines.Count > 0) best = _lines[0];
            if (best == null)
            {
                if (_active != null) _lostAt = now;
                _active = null;
                return;
            }

            bool activeGone = _active == null || !_lines.Contains(_active);
            if (best != _active && (activeGone || _active.RoundTrip - best.RoundTrip > SwitchGain)) Use(best);
        }

        private void Use(Line line)
        {
            _active = line;
            // What the old line may have swallowed goes again; the other side drops what it already has.
            foreach (KeyValuePair<uint, byte[]> entry in _unconfirmed) line.Link.Send(Reliable(entry.Key, entry.Value));
            _lastAcked = 0;
        }

        private byte[] Reliable(uint number, byte[] message)
        {
            return _writer.Clear().Byte(FrameReliable).UInt(number).Raw(message, 0, message.Length).ToArray();
        }

        private void Handle(Line line, byte[] frame, double now)
        {
            var reader = new NetReader(frame);
            switch (reader.Byte())
            {
                case FrameReliable:
                    uint number = reader.UInt();
                    // Each line keeps order and a new line starts with everything unconfirmed, so a
                    // gap can only be a message still on its way on the other line; it comes again.
                    if (number != _lastGot + 1) return;
                    _lastGot = number;
                    _ready.Enqueue(reader.Raw());
                    return;
                case FrameLatest:
                    _ready.Enqueue(reader.Raw());
                    return;
                case FrameAck:
                    uint confirmed = reader.UInt();
                    while (_unconfirmed.Count > 0 && _unconfirmed.Peek().Key <= confirmed) _unconfirmed.Dequeue();
                    return;
                case FramePing:
                    line.Link.Send(_writer.Clear().Byte(FramePong).Double(reader.Double()).Double(now).ToArray());
                    return;
                case FramePong:
                    double sample = now - reader.Double();
                    double theirs = reader.Double();
                    if (sample < 0d || sample > 60d) throw new NetFormatException("Impossible ping.");
                    bool first = line.RoundTrip < 0d;
                    line.RoundTrip = first ? sample : line.RoundTrip + (sample - line.RoundTrip) * (sample < line.RoundTrip ? 0.3d : 0.1d);
                    if (line != _active) return;
                    double offset = theirs + sample * 0.5d - now;
                    // A slow sample says little about the clock; a quick one corrects it.
                    if (first || Math.Abs(offset - ClockOffset) > 1d) ClockOffset = offset;
                    else if (sample <= line.RoundTrip * 1.25d) ClockOffset += (offset - ClockOffset) * 0.1d;
                    return;
                default:
                    throw new NetFormatException("Unknown frame.");
            }
        }
    }
}
