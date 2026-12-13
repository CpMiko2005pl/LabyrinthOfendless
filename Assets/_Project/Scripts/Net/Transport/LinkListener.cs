using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace LabyrinthOfEndless.Net.Transport
{
    /// <summary>
    /// Waits for WebSocket connections on one port. It answers nothing but a WebSocket
    /// handshake, serves no files and keeps only a few strangers waiting at once, so an open
    /// port gives away nothing about the computer behind it.
    /// </summary>
    internal sealed class LinkListener : IDisposable
    {
        private const int MaxStrangers = 16;
        private const int MaxHeader = 8 * 1024;
        private const int HandshakeMilliseconds = 5000;
        private const string KeyHeader = "sec-websocket-key:";
        private const string ProtocolGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

        private readonly TcpListener _listener;
        private readonly string _route;
        private readonly ConcurrentQueue<NetLink> _accepted = new ConcurrentQueue<NetLink>();
        private int _strangers;
        private volatile bool _stopped;

        private LinkListener(TcpListener listener, string route)
        {
            _listener = listener;
            _route = route;
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            new Thread(AcceptLoop) { IsBackground = true, Name = "Net accept" }.Start();
        }

        public int Port { get; }

        /// <summary>Opens a port chosen by the system: on this computer only, or on every network it is in.</summary>
        public static LinkListener Open(bool thisComputerOnly, string route)
        {
            var listener = new TcpListener(thisComputerOnly ? IPAddress.Loopback : IPAddress.Any, 0);
            listener.Start(MaxStrangers);
            return new LinkListener(listener, route);
        }

        public bool TryAccept(out NetLink link) => _accepted.TryDequeue(out link);

        public void Dispose()
        {
            _stopped = true;
            _listener.Stop();
            while (_accepted.TryDequeue(out NetLink link)) link.Close("host stopped");
        }

        internal static string AcceptOf(string key)
        {
            using (SHA1 sha = SHA1.Create())
            {
                return Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + ProtocolGuid)));
            }
        }

        private void AcceptLoop()
        {
            while (!_stopped)
            {
                TcpClient client;
                try
                {
                    client = _listener.AcceptTcpClient();
                }
                catch (Exception)
                {
                    if (_stopped) return;
                    Thread.Sleep(50);
                    continue;
                }

                if (Interlocked.Increment(ref _strangers) > MaxStrangers)
                {
                    Interlocked.Decrement(ref _strangers);
                    client.Close();
                    continue;
                }

                new Thread(() => Greet(client)) { IsBackground = true, Name = "Net handshake" }.Start();
            }
        }

        private void Greet(TcpClient client)
        {
            // One deadline for the whole handshake: a byte every few seconds must not hold the place.
            using (var deadline = new Timer(_ => client.Close(), null, HandshakeMilliseconds, Timeout.Infinite))
            {
                try
                {
                    client.NoDelay = true;
                    string key = FindKey(ReadHeader(client.GetStream()));
                    if (key == null)
                    {
                        Answer(client, "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                        client.Close();
                        return;
                    }

                    Answer(client, "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + AcceptOf(key) + "\r\n\r\n");
                    deadline.Change(Timeout.Infinite, Timeout.Infinite);
                    var link = new ServerLink(client, _route);
                    _accepted.Enqueue(link);
                    if (_stopped) link.Close("host stopped");
                }
                catch (Exception)
                {
                    client.Close();
                }
                finally
                {
                    Interlocked.Decrement(ref _strangers);
                }
            }
        }

        private static string FindKey(string header)
        {
            foreach (string line in header.Split('\n'))
            {
                string trimmed = line.Trim();
                if (!trimmed.StartsWith(KeyHeader, StringComparison.OrdinalIgnoreCase)) continue;
                string key = trimmed.Substring(KeyHeader.Length).Trim();
                return key.Length == 24 ? key : null;
            }

            return null;
        }

        private static string ReadHeader(NetworkStream stream)
        {
            var header = new StringBuilder();
            while (header.Length < MaxHeader)
            {
                int next = stream.ReadByte();
                if (next < 0) break;
                header.Append((char)next);
                int end = header.Length;
                if (next == '\n' && end >= 4 && header[end - 2] == '\r' && header[end - 3] == '\n') return header.ToString();
            }

            throw new FormatException("no request");
        }

        private static void Answer(TcpClient client, string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);
            client.GetStream().Write(bytes, 0, bytes.Length);
        }
    }
}
