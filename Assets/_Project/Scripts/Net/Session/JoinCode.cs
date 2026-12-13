using System;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using LabyrinthOfEndless.Net.Tunnel;

namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>
    /// What a friend pastes: where the host is and the secret that proves they were invited.
    /// <c>luck-practice-randy-words-K7Q2M9XWTA</c> goes through the tunnel,
    /// <c>lan-192-168-1-5-47800-K7Q2M9XWTA</c> straight to a computer in the same home. A code
    /// can lead nowhere else, whatever somebody pastes.
    /// </summary>
    public sealed class JoinCode
    {
        public const int SecretLength = 10;

        private const string LanPrefix = "lan-";
        // Without letters that look alike (I, L, O, U); 32 letters, so 50 bits in ten of them.
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        private JoinCode(Uri address, string place, string secret)
        {
            Address = address;
            Text = place + "-" + secret;
            Secret = secret;
        }

        public Uri Address { get; }

        public string Text { get; }

        public string Secret { get; }

        public bool IsLan => Text.StartsWith(LanPrefix, StringComparison.Ordinal);

        public static string NewSecret()
        {
            var bytes = new byte[SecretLength];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            var secret = new StringBuilder(SecretLength);
            foreach (byte value in bytes) secret.Append(Alphabet[value & 31]);
            return secret.ToString();
        }

        public static JoinCode ForTunnel(string label, string secret)
        {
            return new JoinCode(new Uri("wss://" + label + QuickTunnel.Domain + "/"), label, secret);
        }

        public static JoinCode ForLan(IPAddress address, int port, string secret)
        {
            return new JoinCode(new Uri($"ws://{address}:{port}/"), LanPrefix + address.ToString().Replace('.', '-') + "-" + port, secret);
        }

        /// <summary>Reads a pasted code, forgiving about spaces, case, quotes and a pasted web address.</summary>
        public static bool TryParse(string pasted, out JoinCode code)
        {
            code = null;
            if (string.IsNullOrWhiteSpace(pasted) || pasted.Length > 300) return false;
            var clean = new StringBuilder(pasted.Length);
            foreach (char c in pasted)
            {
                if (c < 128 && (char.IsLetterOrDigit(c) || c == '-')) clean.Append(c);
                else if (!char.IsWhiteSpace(c) && "\"'`.,;:„”".IndexOf(c) < 0) return false;
            }

            string text = clean.ToString().Trim('-');
            int cut = text.LastIndexOf('-');
            if (cut < 1 || text.Length - cut - 1 != SecretLength) return false;
            string secret = text.Substring(cut + 1).ToUpperInvariant().Replace('O', '0').Replace('I', '1').Replace('L', '1');
            foreach (char c in secret) if (Alphabet.IndexOf(c) < 0) return false;
            string place = text.Substring(0, cut).ToLowerInvariant();
            if (place.StartsWith(LanPrefix, StringComparison.Ordinal)) return TryParseLan(place, secret, out code);
            if (place.Length > 63 || place.IndexOf('-') < 0) return false;
            code = ForTunnel(place, secret);
            return true;
        }

        private static bool TryParseLan(string place, string secret, out JoinCode code)
        {
            code = null;
            string[] parts = place.Substring(LanPrefix.Length).Split('-');
            if (parts.Length != 5) return false;
            var bytes = new byte[4];
            for (int i = 0; i < 4; i++) if (!byte.TryParse(parts[i], out bytes[i])) return false;
            var address = new IPAddress(bytes);
            if (!ushort.TryParse(parts[4], out ushort port) || port < 1024 || !PortMapping.IsPrivate(address)) return false;
            code = ForLan(address, port, secret);
            return true;
        }
    }
}
