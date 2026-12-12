using System.Collections.Generic;

namespace LabyrinthOfEndless.UI
{
    /// <summary>
    /// Decides which first-time hint to show and when, without touching the scene: sensors call
    /// <see cref="Trigger"/> when a situation occurs, the view calls <see cref="Update"/> a few
    /// times per second. One hint at a time, each remembered per profile in the store.
    /// </summary>
    public sealed class HintScheduler
    {
        public const string EnabledKey = "Settings.Hints";
        public const string SeenPrefix = "Hints.Seen.";
        public const float ShowSeconds = 5f;
        public const float GapSeconds = 1.5f;
        public const float SpawnGraceSeconds = 2f;

        private readonly ISettingsStore _store;
        private readonly IReadOnlyList<HintDef> _defs;
        private readonly bool[] _pending;
        private float _activeUntil = float.NegativeInfinity;

        public HintScheduler(ISettingsStore store, IReadOnlyList<HintDef> defs)
        {
            _store = store;
            _defs = defs;
            _pending = new bool[defs.Count];
        }

        public bool Enabled
        {
            get => _store.GetInt(EnabledKey, 1) != 0;
            set
            {
                _store.SetInt(EnabledKey, value ? 1 : 0);
                _store.Save();
            }
        }

        /// <summary>The hint on screen now, or null.</summary>
        public HintDef? Current { get; private set; }

        public bool IsSeen(string id) => _store.GetInt(SeenPrefix + id, 0) != 0;

        public bool IsPending(string id)
        {
            int index = IndexOf(id);
            return index >= 0 && _pending[index];
        }

        /// <summary>The situation of hint <paramref name="id"/> has occurred; it waits for its turn unless it was seen or hints are off.</summary>
        public void Trigger(string id)
        {
            int index = IndexOf(id);
            if (index >= 0 && Enabled && !IsSeen(id))
            {
                _pending[index] = true;
            }
        }

        /// <summary>
        /// Returns the hint to start showing now, or null. <paramref name="blocked"/> is true while
        /// something else owns the screen: an announcement, a chase, a pause, a note being read.
        /// </summary>
        public HintDef? Update(float now, float sinceSpawn, bool blocked)
        {
            if (Current.HasValue && now >= _activeUntil)
            {
                Current = null;
            }

            if (Current.HasValue || blocked || !Enabled || sinceSpawn < SpawnGraceSeconds || now < _activeUntil + GapSeconds)
            {
                return null;
            }

            for (int i = 0; i < _defs.Count; i++)
            {
                if (!_pending[i] || _defs[i].NotBefore > sinceSpawn)
                {
                    continue;
                }

                _pending[i] = false;
                _store.SetInt(SeenPrefix + _defs[i].Id, 1);
                _store.Save();
                _activeUntil = now + ShowSeconds;
                Current = _defs[i];
                return Current;
            }

            return null;
        }

        /// <summary>Takes the hint on screen down at once (a chase began).</summary>
        public void Interrupt(float now)
        {
            if (Current.HasValue)
            {
                Current = null;
                _activeUntil = now;
            }
        }

        /// <summary>Forgets every remembered hint, so each fires again at its next occasion.</summary>
        public void ResetSeen()
        {
            ClearSeen(_store, _defs);
            for (int i = 0; i < _pending.Length; i++)
            {
                _pending[i] = false;
            }
        }

        public static void ClearSeen(ISettingsStore store, IReadOnlyList<HintDef> defs)
        {
            for (int i = 0; i < defs.Count; i++)
            {
                store.Delete(SeenPrefix + defs[i].Id);
            }

            store.Save();
        }

        private int IndexOf(string id)
        {
            for (int i = 0; i < _defs.Count; i++)
            {
                if (_defs[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
