using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;

namespace LabyrinthOfEndless.Net.Transport
{
    /// <summary>
    /// One open line to another computer. Whole messages go in and come out in order; the
    /// sockets live on their own threads, so a stall of the game's main thread neither drops
    /// the line nor lets it look dead (an idle line sends a keep-alive every second).
    /// </summary>
    public abstract class NetLink : IDisposable
    {
        private const int KeepAliveMilliseconds = 1000;
        private static readonly byte[] KeepAlive = new byte[0];
        private static readonly Stopwatch Clock = Stopwatch.StartNew();

        private readonly ConcurrentQueue<byte[]> _inbox = new ConcurrentQueue<byte[]>();
        private readonly Outbox _outbox = new Outbox();
        private long _lastHeardMilliseconds;
        private int _closed;
        private long _bytesOut;
        private long _bytesIn;

        protected NetLink(string route)
        {
            Route = route;
            _lastHeardMilliseconds = Clock.ElapsedMilliseconds;
        }

        /// <summary>What kind of line it is, for the log and the lobby: "tunnel" or "direct".</summary>
        public string Route { get; }

        public bool IsOpen => Volatile.Read(ref _closed) == 0;

        /// <summary>Why the line closed, for the log. Never shown to the player.</summary>
        public string CloseReason { get; private set; }

        /// <summary>Longest message the other side may send. Small until it has proved who it is.</summary>
        public int MaxIncoming { get; set; } = 2048;

        public double SilentSeconds => (Clock.ElapsedMilliseconds - Interlocked.Read(ref _lastHeardMilliseconds)) / 1000d;

        public long BytesOut => Interlocked.Read(ref _bytesOut);

        public long BytesIn => Interlocked.Read(ref _bytesIn);

        public void Send(byte[] message, int replaceKey = 0)
        {
            if (IsOpen && !_outbox.Add(message, replaceKey)) Close("send queue full");
        }

        public bool TryReceive(out byte[] message) => _inbox.TryDequeue(out message);

        public void Close(string reason)
        {
            if (Interlocked.Exchange(ref _closed, 1) != 0) return;
            CloseReason = reason;
            _outbox.Close();
            CloseSocket();
        }

        /// <summary>Lets messages already handed over leave before the line closes (a refusal, a goodbye).</summary>
        public void CloseAfterSending(string reason)
        {
            new Thread(() =>
            {
                Thread.Sleep(400);
                Close(reason);
            }) { IsBackground = true, Name = "Net goodbye" }.Start();
        }

        public void Dispose() => Close("disposed");

        protected abstract void Write(byte[] message);

        protected abstract void CloseSocket();

        protected void Heard(byte[] message)
        {
            Interlocked.Exchange(ref _lastHeardMilliseconds, Clock.ElapsedMilliseconds);
            Interlocked.Add(ref _bytesIn, message.Length);
            if (message.Length > 0) _inbox.Enqueue(message);
        }

        protected static void StartThread(ThreadStart body, string name)
        {
            new Thread(body) { IsBackground = true, Name = name }.Start();
        }

        /// <summary>The sending thread's whole life.</summary>
        protected void SendLoop()
        {
            try
            {
                while (IsOpen)
                {
                    byte[] message = _outbox.Take(KeepAliveMilliseconds);
                    if (message == null && _outbox.IsClosed) return;
                    Write(message ?? KeepAlive);
                    if (message != null) Interlocked.Add(ref _bytesOut, message.Length);
                }
            }
            catch (Exception exception)
            {
                Close("send: " + exception.GetBaseException().Message);
            }
        }
    }
}
