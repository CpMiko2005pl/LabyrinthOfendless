using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace LabyrinthOfEndless.Net.Tunnel
{
    /// <summary>
    /// Cloudflare's tunnel program (cloudflared, Apache License 2.0). It is not part of the
    /// game's files: the first time somebody hosts, it is fetched from Cloudflare's own release
    /// page and kept only if it is byte for byte the release this version of the game was
    /// tested with.
    /// </summary>
    internal sealed class TunnelProgram
    {
        public const string Version = "2026.12.0";
        public const string Address = "https://github.com/cloudflare/cloudflared/releases/download/" + Version + "/cloudflared-windows-amd64.exe";
        public const string Sha256 = "d0e5ea55d46d0d28e5b55029f5a960b08751594634eb75e43652aeeb0082bcba";
        public const long Size = 55584112;

        private readonly string _folder;
        private long _got;

        /// <param name="folder">Where the game keeps the program and the empty settings it runs with.</param>
        public TunnelProgram(string folder)
        {
            _folder = folder;
        }

        public string ExePath => System.IO.Path.Combine(_folder, "cloudflared-" + Version + ".exe");

        /// <summary>How much of the download is here, 0 to 1.</summary>
        public float Progress => Clamp01(Interlocked.Read(ref _got) / (double)Size);

        /// <summary>Makes sure the right program is on the disk. Runs on a worker thread; fails with an exception.</summary>
        public Task Ensure(CancellationToken cancel)
        {
            return Task.Run(() =>
            {
                Directory.CreateDirectory(_folder);
                if (File.Exists(ExePath) && Matches(ExePath)) return;
                string partial = ExePath + ".part";
                Download(partial, cancel);
                if (!Matches(partial))
                {
                    File.Delete(partial);
                    throw new InvalidDataException("The downloaded tunnel program is not the expected release.");
                }

                if (File.Exists(ExePath)) File.Delete(ExePath);
                File.Move(partial, ExePath);
            }, cancel);
        }

        internal static bool Matches(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream file = File.OpenRead(path))
            {
                string actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", string.Empty);
                return string.Equals(actual, Sha256, StringComparison.OrdinalIgnoreCase);
            }
        }

        private void Download(string into, CancellationToken cancel)
        {
            Interlocked.Exchange(ref _got, 0);
            var request = (HttpWebRequest)WebRequest.Create(Address);
            request.UserAgent = "cloudflared-download";
            request.Timeout = 20000;
            request.ReadWriteTimeout = 20000;
            using (WebResponse response = request.GetResponse())
            using (Stream from = response.GetResponseStream())
            using (FileStream to = File.Create(into))
            {
                var buffer = new byte[128 * 1024];
                int count;
                while ((count = from.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (Interlocked.Add(ref _got, count) > Size) throw new InvalidDataException("The download is too long.");
                    to.Write(buffer, 0, count);
                }
            }
        }

        private static float Clamp01(double value) => value < 0d ? 0f : value > 1d ? 1f : (float)value;
    }
}
