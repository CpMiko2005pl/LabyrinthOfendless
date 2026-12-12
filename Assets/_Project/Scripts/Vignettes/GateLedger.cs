using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// "The gates remember" (DESIGN 14.3): for every attempt at a world, the farthest gate toward
    /// the Beacon it walked through. The stone at that gate shows one chalk stroke for each earlier
    /// attempt at the same seed that got that far and no farther. Kept apart from the save
    /// (<see cref="GateMemory"/>), so it outlives deaths and new games.
    /// </summary>
    [Serializable]
    public sealed class GateLedger
    {
        /// <summary>Attempts kept; the oldest are forgotten first.</summary>
        public const int MaxAttempts = 256;

        [SerializeField] private List<GateAttempt> _attempts = new List<GateAttempt>();

        [NonSerialized] private int _seed;
        [NonSerialized] private long _current;
        [NonSerialized] private bool _running;

        public IReadOnlyList<GateAttempt> Attempts => _attempts;

        /// <summary>The attempt now being played, 0 when none.</summary>
        public long Current => _running ? _current : 0;

        /// <summary>A new attempt at the world with this seed starts; it is kept once it walks through a gate.</summary>
        public void Begin(int seed, long id)
        {
            _seed = seed;
            _current = id;
            _running = true;
        }

        /// <summary>
        /// The player walked through a gate. True when it is the farthest gate of this attempt so
        /// far, so the ledger changed and wants saving. Only a step into the next region toward the
        /// Beacon is a gate; a jump (the player put back on a saved spot) is not.
        /// </summary>
        public bool Reach(Vector2Int from, Vector2Int to, int depth)
        {
            if (!_running || !IsGate(from, to))
            {
                return false;
            }

            GateAttempt attempt = Find(_current);
            if (attempt == null)
            {
                _attempts.Add(new GateAttempt(_seed, _current, from, to, depth));
                while (_attempts.Count > MaxAttempts)
                {
                    _attempts.RemoveAt(0);
                }

                return true;
            }

            if (depth <= attempt.Depth)
            {
                return false;
            }

            attempt.Reach(from, to, depth);
            return true;
        }

        /// <summary>Earlier attempts at this seed whose farthest gate leads from <paramref name="from"/> into <paramref name="to"/>.</summary>
        public int CountAt(int seed, Vector2Int from, Vector2Int to)
        {
            int count = 0;
            for (int i = 0; i < _attempts.Count; i++)
            {
                GateAttempt attempt = _attempts[i];
                if (attempt.Seed == seed && attempt.From == from && attempt.To == to && !(_running && attempt.Id == _current))
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>The gates out of <paramref name="from"/> that earlier attempts at this seed ended at, with their counts.</summary>
        public void GatesFrom(int seed, Vector2Int from, Dictionary<Vector2Int, int> into)
        {
            into.Clear();
            for (int i = 0; i < _attempts.Count; i++)
            {
                GateAttempt attempt = _attempts[i];
                if (attempt.Seed != seed || attempt.From != from || (_running && attempt.Id == _current))
                {
                    continue;
                }

                into.TryGetValue(attempt.To, out int count);
                into[attempt.To] = count + 1;
            }
        }

        /// <summary>Whether a step from one region into another goes through a gate toward the Beacon.</summary>
        public static bool IsGate(Vector2Int from, Vector2Int to) => to - from == Vector2Int.up;

        private GateAttempt Find(long id)
        {
            for (int i = _attempts.Count - 1; i >= 0; i--)
            {
                if (_attempts[i].Id == id && _attempts[i].Seed == _seed)
                {
                    return _attempts[i];
                }
            }

            return null;
        }
    }
}
