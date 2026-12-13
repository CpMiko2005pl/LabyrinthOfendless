using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Net.Game;
using LabyrinthOfEndless.Net.Session;
using UnityEngine;

namespace LabyrinthOfEndless.Net
{
    /// <summary>
    /// The network as the menu sees it. Until somebody hosts or joins it is one idle object:
    /// no sockets, no threads, no per-frame work.
    /// </summary>
    public sealed class CoopService : ICoopService
    {
        private static readonly CoopMember[] Nobody = new CoopMember[0];
        private static readonly Stopwatch Time = Stopwatch.StartNew();

        private CoopDriver _driver;
        private CoopSession _session;
        private CoopGame _game;
        private string _notice = string.Empty;
        private bool _ending;

        /// <summary>The one service of this game, for tools and the two-process trial.</summary>
        public static CoopService Instance { get; private set; }

        public CoopPhase Phase { get; private set; }

        public bool IsHost => _session != null && _session.IsHost;

        public byte LocalId => _session?.LocalId ?? 0;

        public string Code => (_session as HostSession)?.Code?.Text ?? string.Empty;

        public string Notice => _session is HostSession host && host.Notice.Length > 0 ? host.Notice : _notice;

        public IReadOnlyList<CoopMember> Members => _session?.Members ?? Nobody;

        internal CoopSession Session => _session;

        internal CoopGame Game => _game;

        /// <summary>For tests on this computer: no tunnel, no router.</summary>
        internal static bool HomeOnly { get; set; }

        /// <summary>For trials: no listening beyond this computer, so Windows asks nothing.</summary>
        internal static bool TunnelOnly { get; set; }

        public static double Now => Time.Elapsed.TotalSeconds;

        public void Host(string playerName)
        {
            Leave();
            var options = new HostOptions
            {
                UseTunnel = !HomeOnly,
                UseDirect = !TunnelOnly,
                UseRouter = !HomeOnly && !TunnelOnly,
                Folder = Path.Combine(Application.persistentDataPath, "Coop"),
                Version = GameVersion.Local
            };
            try
            {
                Open(new HostSession(playerName, options, () => Now), CoopPhase.Opening);
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogException(exception);
                Fail(RefusalText.Of(Refusal.TunnelFailed));
            }
        }

        public void Join(string playerName, string code)
        {
            Leave();
            if (!JoinCode.TryParse(code, out JoinCode parsed))
            {
                Fail(RefusalText.Of(Refusal.BadCode));
                return;
            }

            _notice = "Szukam gry…";
            Open(new ClientSession(playerName, parsed, GameVersion.Local, () => Now), CoopPhase.Joining);
        }

        public void StartRun(int seed)
        {
            if (!(_session is HostSession) || Phase != CoopPhase.Lobby) return;
            EnterWorld(seed);
            _game.AnnounceStart(seed);
        }

        public void Leave()
        {
            _notice = string.Empty;
            End();
        }

        /// <summary>A client has been told to start: the same seed, then the host's world state on top.</summary>
        internal void EnterWorld(int seed)
        {
            Phase = CoopPhase.Running;
            Coop.Set(true, _session.IsHost, _session.LocalId);
            Coop.EnterWorld?.Invoke(seed);
            Coop.RaiseChanged();
        }

        internal void EndWith(Refusal reason, string detail = null)
        {
            bool wasRunning = Phase == CoopPhase.Running;
            End();
            Fail(RefusalText.Of(reason, detail));
            if (wasRunning) Coop.LeaveWorld?.Invoke();
        }

        internal void Tick()
        {
            if (_session == null) return;
            _session.Tick();
            if (_session == null) return;
            if (_session.Ended != Refusal.None)
            {
                EndWith(_session.Ended, _session.EndedDetail);
                return;
            }

            CoopPhase phase = Phase;
            if (Phase == CoopPhase.Opening && Code.Length > 0) phase = CoopPhase.Lobby;
            if (Phase == CoopPhase.Joining && _session is ClientSession client && client.IsWelcome)
            {
                phase = CoopPhase.Lobby;
                _notice = "Czekamy, aż host zacznie grę.";
            }

            if (phase != Phase)
            {
                Phase = phase;
                Coop.RaiseChanged();
            }

            _game.Tick();
        }

        private void Open(CoopSession session, CoopPhase phase)
        {
            _session = session;
            _session.Changed += Coop.RaiseChanged;
            _game = new CoopGame(this, session);
            Phase = phase;
            _driver = CoopDriver.Create(this);
            Application.runInBackground = true;
            Coop.RaiseChanged();
        }

        private void Fail(string notice)
        {
            _notice = notice;
            Coop.RaiseChanged();
        }

        private void End()
        {
            if (_session == null || _ending) return;
            _ending = true;
            try
            {
                _game.Dispose();
                _session.Changed -= Coop.RaiseChanged;
                _session.Dispose();
            }
            finally
            {
                _session = null;
                _game = null;
                _ending = false;
                Phase = CoopPhase.Off;
                Coop.Set(false, true);
                if (_driver != null) _driver.Retire();
                _driver = null;
            }

            Coop.RaiseChanged();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            Instance = new CoopService();
            Coop.Service = Instance;
            HomeOnly = false;
            TunnelOnly = false;
        }
    }
}
