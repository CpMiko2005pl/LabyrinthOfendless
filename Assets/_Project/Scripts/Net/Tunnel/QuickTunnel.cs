using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace LabyrinthOfEndless.Net.Tunnel
{
    /// <summary>
    /// A Cloudflare quick tunnel: a public address, random every time and without an account,
    /// that leads to one port on this computer for as long as the program runs. It is started
    /// with its own empty settings and home folder, so a Cloudflare setup the player may have
    /// on this computer is neither read nor changed.
    /// </summary>
    internal sealed class QuickTunnel : IDisposable
    {
        public const string Domain = ".trycloudflare.com";

        private static readonly Regex AddressPattern = new Regex(@"https://([a-z0-9]+(?:-[a-z0-9]+)+)\.trycloudflare\.com", RegexOptions.CultureInvariant);

        private readonly Process _process;
        private readonly ProcessJob _job;
        private readonly Queue<string> _lastLines = new Queue<string>();
        private volatile string _label;
        private volatile bool _registered;

        private QuickTunnel(Process process, ProcessJob job)
        {
            _process = process;
            _job = job;
        }

        /// <summary>The random part of the address, for example "luck-practice-randy-words".</summary>
        public string Label => _label;

        public int ProcessId { get; private set; }

        public bool IsRunning
        {
            get
            {
                try
                {
                    return !_process.HasExited;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>The last lines the program wrote, for the game's log.</summary>
        public string LastLines
        {
            get { lock (_lastLines) return string.Join("\n", _lastLines); }
        }

        /// <summary>Starts the program and waits until the address is known and answers look-ups from outside.</summary>
        public static Task<QuickTunnel> Open(string exePath, string folder, int port, CancellationToken cancel)
        {
            return Task.Run(() =>
            {
                QuickTunnel tunnel = Start(exePath, folder, port);
                try
                {
                    tunnel.WaitUntilKnown(cancel);
                    return tunnel;
                }
                catch
                {
                    tunnel.Dispose();
                    throw;
                }
            }, cancel);
        }

        public static string FindLabel(string line)
        {
            Match match = AddressPattern.Match(line);
            // The program's own service address must not be taken for the tunnel's.
            return match.Success && match.Groups[1].Value != "api" ? match.Groups[1].Value : null;
        }

        public void Dispose()
        {
            try
            {
                if (!_process.HasExited) _process.Kill();
            }
            catch (Exception)
            {
                // Already gone.
            }

            _job.Dispose();
            _process.Dispose();
        }

        private static QuickTunnel Start(string exePath, string folder, int port)
        {
            string home = Path.Combine(folder, "home");
            Directory.CreateDirectory(home);
            string settings = Path.Combine(folder, "empty.yml");
            File.WriteAllText(settings, "{}\n");

            var info = new ProcessStartInfo(exePath, $"tunnel --config \"{settings}\" --no-autoupdate --url http://127.0.0.1:{port}")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                WorkingDirectory = folder
            };
            var foreign = new List<string>();
            foreach (string name in info.EnvironmentVariables.Keys)
            {
                if (name.StartsWith("TUNNEL_", StringComparison.OrdinalIgnoreCase)) foreign.Add(name);
            }

            foreach (string name in foreign) info.EnvironmentVariables.Remove(name);
            info.EnvironmentVariables["USERPROFILE"] = home;
            info.EnvironmentVariables["HOME"] = home;

            var job = new ProcessJob();
            var process = new Process { StartInfo = info };
            var tunnel = new QuickTunnel(process, job);
            process.ErrorDataReceived += (_, e) => tunnel.OnLine(e.Data);
            process.Start();
            job.Add(process);
            tunnel.ProcessId = process.Id;
            process.BeginErrorReadLine();
            return tunnel;
        }

        private void OnLine(string line)
        {
            if (line == null) return;
            lock (_lastLines)
            {
                _lastLines.Enqueue(line);
                while (_lastLines.Count > 12) _lastLines.Dequeue();
            }

            _label ??= FindLabel(line);
            if (line.Contains("Registered tunnel connection")) _registered = true;
        }

        private void WaitUntilKnown(CancellationToken cancel)
        {
            var clock = Stopwatch.StartNew();
            while (_label == null || !_registered)
            {
                cancel.ThrowIfCancellationRequested();
                if (!IsRunning) throw new InvalidOperationException("The tunnel program stopped.\n" + LastLines);
                if (clock.Elapsed.TotalSeconds > 40d) throw new TimeoutException("The tunnel did not open.\n" + LastLines);
                Thread.Sleep(50);
            }

            // The name needs a few seconds to appear in the world's address book. A friend who
            // asks too early may have "no such name" remembered for minutes by their provider,
            // so the code is shown only when a public resolver knows the name.
            while (!IsKnownOutside(_label + Domain))
            {
                cancel.ThrowIfCancellationRequested();
                if (clock.Elapsed.TotalSeconds > 60d) return;
                Thread.Sleep(600);
            }
        }

        private static bool IsKnownOutside(string host)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create("https://cloudflare-dns.com/dns-query?type=A&name=" + host);
                request.Accept = "application/dns-json";
                request.Timeout = 4000;
                using (WebResponse response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    return reader.ReadToEnd().Contains("\"Answer\"");
                }
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
