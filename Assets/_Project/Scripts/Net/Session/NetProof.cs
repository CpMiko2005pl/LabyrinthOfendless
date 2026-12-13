using System;
using System.Security.Cryptography;
using System.Text;

namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>
    /// Shows that the other side knows a secret without sending it: the answer to a random
    /// question that only the holder of the secret can compute.
    /// </summary>
    internal static class NetProof
    {
        public const int QuestionLength = 16;
        public const int AnswerLength = 32;

        public static byte[] Random(int length)
        {
            var bytes = new byte[length];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            return bytes;
        }

        public static byte[] Answer(string secret, byte[] question) => Answer(Encoding.UTF8.GetBytes(secret), question);

        public static byte[] Answer(byte[] secret, byte[] question)
        {
            using (var hmac = new HMACSHA256(secret)) return hmac.ComputeHash(question);
        }

        /// <summary>Takes the same time whatever is wrong, so guessing learns nothing from it.</summary>
        public static bool Same(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int difference = 0;
            for (int i = 0; i < a.Length; i++) difference |= a[i] ^ b[i];
            return difference == 0;
        }
    }
}
