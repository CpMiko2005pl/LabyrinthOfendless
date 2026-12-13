using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;

namespace LabyrinthOfEndless.Net.Transport
{
    /// <summary>The joining player's end: a WebSocket, secure through the tunnel and plain on a direct route.</summary>
    internal sealed class ClientLink : NetLink
    {
        private readonly ClientWebSocket _socket;

        private ClientLink(ClientWebSocket socket, string route) : base(route)
        {
            _socket = socket;
            MaxIncoming = 1024 * 1024;
            StartThread(SendLoop, "Net send");
            StartThread(ReceiveLoop, "Net receive");
        }

        /// <summary>Opens the line on a worker thread. The task fails when nobody answers in time.</summary>
        public static Task<NetLink> Open(Uri address, string route, int timeoutMilliseconds)
        {
            return Task.Run<NetLink>(async () =>
            {
                var socket = new ClientWebSocket();
                try
                {
                    // The game sends its own keep-alive.
                    socket.Options.KeepAliveInterval = TimeSpan.Zero;
                    using (var limit = new CancellationTokenSource(timeoutMilliseconds))
                    {
                        Task connecting = socket.ConnectAsync(address, limit.Token);
                        // Mono does not always honour the token while a TCP connect hangs.
                        if (await Task.WhenAny(connecting, Task.Delay(timeoutMilliseconds)).ConfigureAwait(false) != connecting)
                        {
                            _ = connecting.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                            throw new TimeoutException();
                        }

                        await connecting.ConfigureAwait(false);
                    }

                    return new ClientLink(socket, route);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            });
        }

        protected override void Write(byte[] message)
        {
            _socket.SendAsync(new ArraySegment<byte>(message), WebSocketMessageType.Binary, true, CancellationToken.None).GetAwaiter().GetResult();
        }

        protected override void CloseSocket()
        {
            try
            {
                _socket.Abort();
                _socket.Dispose();
            }
            catch (Exception)
            {
                // Already gone.
            }
        }

        private void ReceiveLoop()
        {
            try
            {
                var buffer = new byte[16 * 1024];
                while (IsOpen)
                {
                    int length = 0;
                    WebSocketReceiveResult result;
                    do
                    {
                        if (length == buffer.Length)
                        {
                            if (buffer.Length >= MaxIncoming) throw new InvalidOperationException("message too long");
                            Array.Resize(ref buffer, Math.Min(buffer.Length * 2, MaxIncoming));
                        }

                        result = _socket.ReceiveAsync(new ArraySegment<byte>(buffer, length, buffer.Length - length), CancellationToken.None).GetAwaiter().GetResult();
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            Close("closed by the other side");
                            return;
                        }

                        length += result.Count;
                    }
                    while (!result.EndOfMessage);

                    var message = new byte[length];
                    Buffer.BlockCopy(buffer, 0, message, 0, length);
                    Heard(message);
                }
            }
            catch (Exception exception)
            {
                Close("receive: " + exception.GetBaseException().Message);
            }
        }
    }
}
