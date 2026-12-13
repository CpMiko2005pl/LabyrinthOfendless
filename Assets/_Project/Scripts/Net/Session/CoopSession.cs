using System;
using System.Collections.Generic;
using System.Text;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>What the host's and the joined player's side of a shared game have in common.</summary>
    internal abstract class CoopSession : IDisposable
    {
        public const int MaxName = 16;

        private readonly Dictionary<MessageKind, Action<byte, NetReader>> _handlers = new Dictionary<MessageKind, Action<byte, NetReader>>();

        protected CoopSession(Func<double> clock)
        {
            Clock = clock;
        }

        /// <summary>Raised when the members, the phase or the notice changed.</summary>
        public event Action Changed;

        public Func<double> Clock { get; }

        public abstract bool IsHost { get; }

        public abstract byte LocalId { get; }

        /// <summary>Set once, when the game is over for this computer.</summary>
        public Refusal Ended { get; protected set; }

        public string EndedDetail { get; protected set; }

        /// <summary>The host's clock now, as well as this computer knows it.</summary>
        public abstract double HostTime { get; }

        public abstract IReadOnlyList<CoopMember> Members { get; }

        public void On(MessageKind kind, Action<byte, NetReader> handler) => _handlers[kind] = handler;

        /// <summary>Must arrive. To the host from a client; to one member from the host.</summary>
        public abstract void Send(byte to, byte[] message);

        /// <summary>Must arrive. Host: to everyone but <paramref name="except"/>; client: to the host.</summary>
        public abstract void SendAll(byte[] message, byte except = byte.MaxValue);

        /// <summary>A state that the next one replaces; may be lost on a bad line.</summary>
        public abstract void SendLatest(byte[] message, int key, byte except = byte.MaxValue);

        public abstract void Tick();

        public abstract void Dispose();

        /// <summary>A name fit to show: no control or markup characters, not too long, never empty.</summary>
        public static string CleanName(string name)
        {
            var clean = new StringBuilder();
            foreach (char c in name ?? string.Empty)
            {
                if (char.IsControl(c) || c == '<' || c == '>' || char.IsSurrogate(c)) continue;
                if (clean.Length < MaxName) clean.Append(c);
            }

            string result = clean.ToString().Trim();
            return result.Length == 0 ? "Gracz" : result;
        }

        protected void RaiseChanged() => Changed?.Invoke();

        /// <summary>Hands a message to whoever handles its kind. A malformed one throws.</summary>
        protected void Dispatch(byte from, byte[] message)
        {
            var reader = new NetReader(message);
            var kind = (MessageKind)reader.Byte();
            if (!_handlers.TryGetValue(kind, out Action<byte, NetReader> handler)) return;
            try
            {
                handler(from, reader);
            }
            catch (NetFormatException)
            {
                throw;
            }
            catch (Exception exception)
            {
                // A fault in one system must not end everyone's game.
                Debug.LogException(exception);
            }
        }
    }
}
