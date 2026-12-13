using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace LabyrinthOfEndless.Net.Transport
{
    /// <summary>
    /// Messages waiting to leave on one link, filled by the game and drained by the link's own
    /// thread. A message with a replace key takes the place of an older one with the same key
    /// that has not left yet, so a slow line carries fresh positions instead of a growing queue.
    /// </summary>
    internal sealed class Outbox
    {
        /// <summary>More than this waiting means the other side stopped reading; the link is given up.</summary>
        public const int MaxWaitingBytes = 4 * 1024 * 1024;

        private struct Entry
        {
            public byte[] Data;
            public int Key;
            public double Due;
        }

        private readonly LinkedList<Entry> _waiting = new LinkedList<Entry>();
        private readonly Dictionary<int, LinkedListNode<Entry>> _byKey = new Dictionary<int, LinkedListNode<Entry>>();
        private readonly NetConditions _conditions = NetConditions.Current;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private int _bytes;
        private double _lastDue;
        private bool _closed;

        public bool IsClosed
        {
            get { lock (_waiting) return _closed; }
        }

        /// <summary>False when the queue has overflowed or was closed.</summary>
        public bool Add(byte[] data, int replaceKey)
        {
            lock (_waiting)
            {
                if (_closed || _bytes + data.Length > MaxWaitingBytes) return false;
                if (replaceKey != 0 && _byKey.TryGetValue(replaceKey, out LinkedListNode<Entry> old))
                {
                    Entry entry = old.Value;
                    _bytes += data.Length - entry.Data.Length;
                    entry.Data = data;
                    old.Value = entry;
                    return true;
                }

                double due = 0d;
                if (_conditions != null)
                {
                    // A simulated late message is already "on the wire": a newer one must not replace it.
                    replaceKey = 0;
                    due = Math.Max(_lastDue, _conditions.DueAt(_clock.Elapsed.TotalSeconds));
                    _lastDue = due;
                }

                LinkedListNode<Entry> node = _waiting.AddLast(new Entry { Data = data, Key = replaceKey, Due = due });
                if (replaceKey != 0) _byKey[replaceKey] = node;
                _bytes += data.Length;
                Monitor.Pulse(_waiting);
                return true;
            }
        }

        /// <summary>Waits up to <paramref name="milliseconds"/> for a message. Null when none came or the box is closed.</summary>
        public byte[] Take(int milliseconds)
        {
            double giveUp = _clock.Elapsed.TotalSeconds + milliseconds / 1000d;
            lock (_waiting)
            {
                while (!_closed)
                {
                    double now = _clock.Elapsed.TotalSeconds;
                    double wait = giveUp - now;
                    if (_waiting.First != null)
                    {
                        Entry entry = _waiting.First.Value;
                        if (entry.Due <= now)
                        {
                            _waiting.RemoveFirst();
                            if (entry.Key != 0) _byKey.Remove(entry.Key);
                            _bytes -= entry.Data.Length;
                            return entry.Data;
                        }

                        wait = Math.Min(wait, entry.Due - now);
                    }

                    if (giveUp <= now) return null;
                    Monitor.Wait(_waiting, Math.Max(1, (int)Math.Ceiling(wait * 1000d)));
                }

                return null;
            }
        }

        public void Close()
        {
            lock (_waiting)
            {
                _closed = true;
                Monitor.PulseAll(_waiting);
            }
        }
    }
}
