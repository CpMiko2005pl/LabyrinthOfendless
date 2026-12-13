using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// The shared world's changes in one place (co-op, <c>docs/multiplayer.md</c>), so the
    /// network never reaches inside a system. Every system with state that all players share
    /// (loot, notes, doors, traps, barriers, cages, traders, Przesunięcie, clock, weather):
    /// <list type="number">
    /// <item>calls <see cref="Report"/> when its state changed on the computer that decides;</item>
    /// <item>registers, for its kind, how to apply a received change, how to handle a client's
    /// request, and how to list its current state for a player who joins (<see cref="Register"/>);</item>
    /// <item>on a client, asks with <see cref="Submit"/> before doing something the host decides.</item>
    /// </list>
    /// In single player nobody listens: <see cref="Report"/> costs one null check and
    /// <see cref="Submit"/> always says "go on", so the game does exactly what it did before.
    /// </summary>
    public static class WorldChanges
    {
        private sealed class Entry
        {
            public Action<WorldChange> Apply;
            public Func<WorldChange, bool> Handle;
            public Action<List<WorldChange>> Collect;
        }

        private static readonly Entry[] Entries = new Entry[256];

        /// <summary>Raised where the world is decided (solo, host) after a shared change happened there. The network sends it to everyone.</summary>
        public static event Action<WorldChange> Happened;

        /// <summary>Raised on a client that wants a change only the host may make. The network sends it to the host.</summary>
        public static event Action<WorldChange> Requested;

        /// <summary>
        /// Whether this computer decides the world. Set by the network (for example to
        /// <c>() =&gt; Coop.HasAuthority</c>); null means it does (single player).
        /// </summary>
        public static Func<bool> AuthoritySource { get; set; }

        public static bool HasAuthority => AuthoritySource == null || AuthoritySource();

        /// <summary>True while a received change is being applied: systems must not report it back.</summary>
        public static bool IsApplying { get; private set; }

        /// <summary>
        /// Tells the world system for <paramref name="kind"/>: how to apply a change the host
        /// sent, how to handle a client's request (check, do, <see cref="Report"/>, return true;
        /// or refuse with false) and how to list its current state for a joining player.
        /// One system per kind; registering again replaces it.
        /// </summary>
        public static void Register(WorldChangeKind kind, Action<WorldChange> apply, Func<WorldChange, bool> handle = null,
            Action<List<WorldChange>> collect = null)
        {
            Entries[(byte)kind] = new Entry { Apply = apply, Handle = handle, Collect = collect };
        }

        /// <summary>Removes the registration of <paramref name="kind"/> if it still is <paramref name="apply"/>'s.</summary>
        public static void Unregister(WorldChangeKind kind, Action<WorldChange> apply)
        {
            Entry entry = Entries[(byte)kind];
            if (entry != null && entry.Apply == apply)
            {
                Entries[(byte)kind] = null;
            }
        }

        public static bool IsRegistered(WorldChangeKind kind) => Entries[(byte)kind] != null;

        /// <summary>A shared change happened on this computer. Ignored on a client and while applying a received change.</summary>
        public static void Report(in WorldChange change)
        {
            if (IsApplying || Happened == null || !HasAuthority)
            {
                return;
            }

            Happened.Invoke(change);
        }

        /// <summary>
        /// Before doing something the host decides (taking loot, opening a cage): true when this
        /// computer decides (single player, host), so the caller goes on and reports; on a client
        /// the request goes to the host and the answer comes back through <see cref="Apply"/>.
        /// </summary>
        public static bool Submit(in WorldChange request)
        {
            if (HasAuthority)
            {
                return true;
            }

            Requested?.Invoke(request);
            return false;
        }

        /// <summary>Network, on a client: the host says this happened. Returns false when no system knows the kind.</summary>
        public static bool Apply(in WorldChange change)
        {
            Entry entry = Entries[(byte)change.Kind];
            if (entry?.Apply == null)
            {
                return false;
            }

            IsApplying = true;
            try
            {
                entry.Apply(change);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                IsApplying = false;
            }

            return true;
        }

        /// <summary>Network, on the host: a client asks for a change. The system checks it, does it and reports it.</summary>
        public static bool Handle(in WorldChange request)
        {
            Entry entry = Entries[(byte)request.Kind];
            if (entry?.Handle == null)
            {
                return false;
            }

            try
            {
                return entry.Handle(request);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return false;
            }
        }

        /// <summary>For a player who joins: every shared state that differs from the freshly generated world.</summary>
        public static void Collect(List<WorldChange> into)
        {
            for (int i = 0; i < Entries.Length; i++)
            {
                Action<List<WorldChange>> collect = Entries[i]?.Collect;
                if (collect == null)
                {
                    continue;
                }

                try
                {
                    collect(into);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        /// <summary>Forgets every registration and listener (tests, Play start).</summary>
        public static void Clear()
        {
            Array.Clear(Entries, 0, Entries.Length);
            Happened = null;
            Requested = null;
            AuthoritySource = null;
            IsApplying = false;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Clear();
    }
}
