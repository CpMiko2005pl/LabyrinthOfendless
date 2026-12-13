using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>What <see cref="WorldShifts.Advance"/> asks of the world this frame.</summary>
    public enum ShiftStep
    {
        None,

        /// <summary>The warning begins: grinding stone, shaking ground, dust from the walls.</summary>
        WarningStarted,

        /// <summary>The warning is over and nothing holds the walls back: rebuild now.</summary>
        Due,
    }

    /// <summary>
    /// The Shift of one run (DESIGN 3.7): the labyrinth rebuilds the regions the player has left
    /// far behind. Keeps the version of every region the run knows, counts the time played and
    /// decides when the next Shift warns and when it happens (<see cref="ShiftSchedule"/>);
    /// never while something holds it back (a chase, an episode of the One), and only after
    /// things have been calm for <see cref="ShiftSchedule.CalmSeconds"/>. The world asks it every
    /// frame and does what it says. Plain C#, so it can be tested without a scene.
    /// </summary>
    public sealed class WorldShifts
    {
        private static ShiftRecord s_pending;

        private readonly int _worldSeed;
        private readonly List<Vector2Int> _known = new List<Vector2Int>(64);
        private readonly List<Vector2Int> _rebuilt = new List<Vector2Int>(64);
        private float _calm;

        public WorldShifts(int worldSeed, ShiftRecord restored = null)
        {
            _worldSeed = worldSeed;
            Versions = new RegionVersions();
            NextAt = ShiftSchedule.FirstAt(worldSeed);
            SinceWarning = float.MaxValue;
            if (restored == null)
            {
                return;
            }

            for (int i = 0; i < restored.Versions.Count; i++)
            {
                Versions.Set(restored.Versions[i].Key, restored.Versions[i].Value);
            }

            Count = Mathf.Max(0, restored.Count);
            NextAt = Mathf.Max(0f, restored.SecondsToNext);
            SafeRegion = restored.SafeRegion;
        }

        /// <summary>
        /// True while something holds the walls still, besides an episode of the One, which the
        /// world checks itself (<see cref="Core.Dread.EpisodeActive"/>). The chase is wired in by
        /// a small assembly that may see the enemies.
        /// </summary>
        public static Func<bool> Holding { get; set; }

        /// <summary>When false the labyrinth never shifts (tools that measure the world).</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>A saved state for the next world to start from ("Kontynuuj"). The world takes it once.</summary>
        public static void Restore(ShiftRecord record)
        {
            s_pending = record;
        }

        /// <summary>The state given to <see cref="Restore"/>, once; null for a new run.</summary>
        public static ShiftRecord TakePending()
        {
            ShiftRecord record = s_pending;
            s_pending = null;
            return record;
        }

        /// <summary>The version of every region the run knows.</summary>
        public RegionVersions Versions { get; }

        /// <summary>Shifts so far in the run.</summary>
        public int Count { get; private set; }

        /// <summary>Seconds of play counted since the world started.</summary>
        public float Clock { get; private set; }

        /// <summary>Clock reading at which the next Shift falls due.</summary>
        public float NextAt { get; private set; }

        public float SecondsToNext => Mathf.Max(0f, NextAt - Clock);

        /// <summary>True from the start of the warning until the walls move.</summary>
        public bool IsWarning { get; private set; }

        /// <summary>Seconds of play since the last warning began; very large before the first.</summary>
        public float SinceWarning { get; private set; }

        /// <summary>How hard the ground shakes right now, 0 to 1.</summary>
        public float Tremor => ShiftSchedule.Tremor(SinceWarning);

        /// <summary>The region of the hideout of the last save; it never changes.</summary>
        public Vector2Int? SafeRegion { get; set; }

        /// <summary>The regions the last Shift rebuilt.</summary>
        public IReadOnlyList<Vector2Int> LastRebuilt => _rebuilt;

        /// <summary>
        /// Counts <paramref name="deltaTime"/> seconds of play and says what is to happen now.
        /// </summary>
        /// <param name="holding">True while something holds the walls still.</param>
        public ShiftStep Advance(float deltaTime, bool holding)
        {
            if (deltaTime <= 0f)
            {
                return ShiftStep.None;
            }

            Clock += deltaTime;
            if (SinceWarning < float.MaxValue)
            {
                SinceWarning += deltaTime;
            }

            _calm = holding ? 0f : _calm + deltaTime;
            if (IsWarning)
            {
                // A chase that starts during the warning holds the walls until it is over.
                if (SinceWarning < ShiftSchedule.WarningSeconds || holding)
                {
                    return ShiftStep.None;
                }

                IsWarning = false;
                return ShiftStep.Due;
            }

            if (Clock < NextAt || holding || _calm < ShiftSchedule.CalmSeconds)
            {
                return ShiftStep.None;
            }

            IsWarning = true;
            SinceWarning = 0f;
            return ShiftStep.WarningStarted;
        }

        /// <summary>Brings the next Shift forward (or back) to <paramref name="seconds"/> from now. For tests and tools.</summary>
        public void DueIn(float seconds)
        {
            NextAt = Clock + Mathf.Max(0f, seconds);
        }

        /// <summary>
        /// Rebuilds: raises the version of every region <see cref="ShiftPlanner"/> picks and
        /// schedules the next Shift. The caller lets go of what it keeps of those regions.
        /// </summary>
        /// <param name="player">The player's region.</param>
        /// <param name="inUse">True for a region of which something is built or wanted.</param>
        /// <returns>The regions rebuilt, sorted by row and then column; valid until the next call.</returns>
        public IReadOnlyList<Vector2Int> Rebuild(Vector2Int player, Func<Vector2Int, bool> inUse)
        {
            Versions.CopyRegionsTo(_known);
            ShiftPlanner.Plan(_known, player, SafeRegion, inUse, _rebuilt);
            for (int i = 0; i < _rebuilt.Count; i++)
            {
                Versions.Bump(_rebuilt[i]);
            }

            Count++;
            IsWarning = false;
            NextAt = Clock + ShiftSchedule.Interval(_worldSeed, Count);
            return _rebuilt;
        }

        // ---- Co-op (docs/multiplayer.md): only the host decides; a client follows ----

        /// <summary>A client starts the warning the host announced (tremor, dust, sound follow from it).</summary>
        public void WarnNow()
        {
            IsWarning = true;
            SinceWarning = 0f;
        }

        /// <summary>
        /// A client applies the host's Shift: the listed regions get the host's versions and are
        /// returned (sorted like <see cref="Rebuild"/>) so the caller lets go of what it keeps of them.
        /// </summary>
        public IReadOnlyList<Vector2Int> ApplyRemote(int count, IReadOnlyList<KeyValuePair<Vector2Int, int>> versions)
        {
            _rebuilt.Clear();
            for (int i = 0; i < versions.Count; i++)
            {
                if (Versions.Get(versions[i].Key) == versions[i].Value)
                {
                    continue;
                }

                Versions.Set(versions[i].Key, versions[i].Value);
                _rebuilt.Add(versions[i].Key);
            }

            _rebuilt.Sort(RegionVersions.Compare);
            Count = Mathf.Max(Count, count);
            IsWarning = false;
            NextAt = Clock + ShiftSchedule.Interval(_worldSeed, Count);
            return _rebuilt;
        }

        /// <summary>"x,y,v;x,y,v" for the regions given, with their versions now.</summary>
        public static string EncodeVersions(IReadOnlyList<Vector2Int> regions, RegionVersions versions)
        {
            var text = new System.Text.StringBuilder(regions.Count * 10);
            for (int i = 0; i < regions.Count; i++)
            {
                if (i > 0) text.Append(';');
                text.Append(regions[i].x.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                    .Append(regions[i].y.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                    .Append(versions.Get(regions[i]).ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            return text.ToString();
        }

        /// <summary>Reads <see cref="EncodeVersions"/>; false (and nothing added) when the text is malformed.</summary>
        public static bool TryDecodeVersions(string text, List<KeyValuePair<Vector2Int, int>> into)
        {
            into.Clear();
            if (string.IsNullOrEmpty(text))
            {
                return true;
            }

            string[] entries = text.Split(';');
            for (int i = 0; i < entries.Length; i++)
            {
                string[] parts = entries[i].Split(',');
                if (parts.Length != 3
                    || !int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int x)
                    || !int.TryParse(parts[1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int y)
                    || !int.TryParse(parts[2], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int version)
                    || version < 0)
                {
                    into.Clear();
                    return false;
                }

                into.Add(new KeyValuePair<Vector2Int, int>(new Vector2Int(x, y), version));
            }

            return true;
        }

        /// <summary>What a save keeps of the Shift.</summary>
        public ShiftRecord Capture()
        {
            var record = new ShiftRecord
            {
                Count = Count,
                SecondsToNext = SecondsToNext,
                SafeRegion = SafeRegion,
            };

            Versions.CopyTo(record.Versions);
            return record;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_pending = null;
            Holding = null;
            Enabled = true;
        }
    }
}
