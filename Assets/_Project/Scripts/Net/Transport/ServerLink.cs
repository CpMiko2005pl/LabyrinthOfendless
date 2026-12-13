using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace LabyrinthOfEndless.Net.Transport
{
    /// <summary>The host's end of a WebSocket, over a TCP connection whose handshake is already done.</summary>
    internal sealed class ServerLink : NetLink
    {
        private const int OpText = 1;
        private const int OpBinary = 2;
        private const int OpClose = 8;
        private const int OpPing = 9;
        private const int OpPong = 10;

        private readonly TcpClient _client;
        private readonly NetworkStream _stream;
        private readonly object _writing = new object();

        public ServerLink(TcpClient client, string route) : base(route)
        {
            _client = client;
            _stream = client.GetStream();
            _stream.ReadTimeout = Timeout.Infinite;
            StartThread(SendLoop, "Net send");
            StartThread(ReceiveLoop, "Net receive");
        }

        protected override void Write(byte[] message) => WriteFrame(OpBinary, message);

        protected override void CloseSocket()
        {
            try
            {
                _client.Close();
            }
            catch (Exception)
            {
                // Already gone.
            }
        }

        private void WriteFrame(int opcode, byte[] data)
        {
            int head = data.Length < 126 ? 2 : data.Length <= ushort.MaxValue ? 4 : 10;
            var frame = new byte[head + data.Length];
            frame[0] = (byte)(0x80 | opcode);
            if (head == 2)
            {
                frame[1] = (byte)data.Length;
            }
            else if (head == 4)
            {
                frame[1] = 126;
                frame[2] = (byte)(data.Length >> 8);
                frame[3] = (byte)data.Length;
            }
            else
            {
                frame[1] = 127;
                for (int i = 0; i < 4; i++) frame[6 + i] = (byte)(data.Length >> (24 - 8 * i));
            }

            Buffer.BlockCopy(data, 0, frame, head, data.Length);
            lock (_writing) _stream.Write(frame, 0, frame.Length);
        }

        private void ReceiveLoop()
        {
            try
            {
                var head = new byte[8];
                var mask = new byte[4];
                byte[] partial = null;
                while (IsOpen)
                {
                    ReadExactly(head, 2);
                    bool final = (head[0] & 0x80) != 0;
                    int opcode = head[0] & 0x0F;
                    // Clients must mask, and no extension that would use the reserved bits was agreed.
                    if ((head[1] & 0x80) == 0 || (head[0] & 0x70) != 0) throw new IOException("bad frame");
                    long length = head[1] & 0x7F;
                    if (length == 126)
                    {
                        ReadExactly(head, 2);
                        length = head[0] << 8 | head[1];
                    }
                    else if (length == 127)
                    {
                        ReadExactly(head, 8);
                        length = 0;
                        for (int i = 0; i < 8; i++) length = length << 8 | head[i];
                    }

                    int before = partial?.Length ?? 0;
                    if (length < 0 || length > MaxIncoming - before) throw new IOException("message too long");
                    ReadExactly(mask, 4);
                    var data = new byte[length];
                    ReadExactly(data, data.Length);
                    for (int i = 0; i < data.Length; i++) data[i] ^= mask[i & 3];

                    switch (opcode)
                    {
                        case OpClose:
                            Close("closed by the other side");
                            return;
                        case OpPing:
                            WriteFrame(OpPong, data);
                            continue;
                        case OpPong:
                            continue;
                        case OpText:
                        case int unknown when unknown > OpBinary:
                            throw new IOException("unexpected frame");
                    }

                    if (before > 0)
                    {
                        var joined = new byte[before + data.Length];
                        Buffer.BlockCopy(partial, 0, joined, 0, before);
                        Buffer.BlockCopy(data, 0, joined, before, data.Length);
                        data = joined;
                    }

                    if (final) Heard(data);
                    partial = final ? null : data;
                }
            }
            catch (Exception exception)
            {
                Close("receive: " + exception.GetBaseException().Message);
            }
        }

        private void ReadExactly(byte[] into, int count)
        {
            int at = 0;
            while (at < count)
            {
                int got = _stream.Read(into, at, count - at);
                if (got <= 0) throw new IOException("connection closed");
                at += got;
            }
        }
    }
}
