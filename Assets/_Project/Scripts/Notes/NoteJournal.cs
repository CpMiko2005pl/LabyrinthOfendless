using System;
using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Notes
{
    /// <summary>
    /// The journal: every page the player has picked up, in the order found, kept in its own
    /// file (<c>journal.json</c> in <see cref="Application.persistentDataPath"/>), apart from the
    /// checkpoint that death deletes. It also remembers, per world seed, which note places the
    /// current run has emptied, so a page taken there does not come back when the area reloads
    /// or the run is continued; death forgets that run, never the pages.
    /// </summary>
    public static class NoteJournal
    {
        public const string FileName = "journal.json";
        private const int Version = 1;
        private const int KeptRuns = 8;

        [Serializable]
        private sealed class RunRecord
        {
            public int seed;
            public List<long> spots = new();
        }

        [Serializable]
        private sealed class Data
        {
            public int version = Version;
            public List<string> found = new();
            public List<RunRecord> runs = new();
        }

        private static string s_path;
        private static Data s_data;
        private static readonly List<FieldNote> s_collected = new();
        private static readonly HashSet<string> s_found = new();
        private static bool s_runActive;
        private static int s_runSeed;
        private static int s_endedRunFound;

        /// <summary>Raised after a page is added or the journal is read again from disk.</summary>
        public static event Action Changed;

        /// <summary>Where the journal lives. Tests point it at a temporary file.</summary>
        public static string StoragePath
        {
            get => s_path ??= Path.Combine(Application.persistentDataPath, FileName);
            set
            {
                s_path = value;
                s_data = null;
                s_runActive = false;
                s_endedRunFound = 0;
            }
        }

        /// <summary>Pages found so far, across all runs, in the order they were found.</summary>
        public static IReadOnlyList<FieldNote> Collected
        {
            get
            {
                Load();
                return s_collected;
            }
        }

        public static int Count => Collected.Count;

        /// <summary>Number of pages the story has in all.</summary>
        public static int Total => NoteCatalog.Count;

        public static bool Contains(FieldNote note)
        {
            Load();
            return note != null && s_found.Contains(note.id);
        }

        /// <summary>
        /// Pages picked up in the current run (continued runs included); after death, the
        /// number the run ended with, for the summary.
        /// </summary>
        public static int FoundThisRun => s_runActive ? FindRun(s_runSeed)?.spots.Count ?? 0 : s_endedRunFound;

        /// <summary>The run in the world with this seed starts or continues.</summary>
        public static void BeginRun(int seed)
        {
            Load();
            s_runSeed = seed;
            s_runActive = true;
            s_endedRunFound = 0;
            var run = FindRun(seed);
            if (run != null)
            {
                // Most recently played last, so pruning drops the oldest.
                s_data.runs.Remove(run);
                s_data.runs.Add(run);
            }
        }

        /// <summary>Death: the run is over and its emptied places are forgotten. The pages stay.</summary>
        public static void EndRun()
        {
            if (!s_runActive) return;
            s_endedRunFound = FoundThisRun;
            s_runActive = false;
            if (s_data.runs.RemoveAll(r => r.seed == s_runSeed) > 0) Save();
        }

        /// <summary>A new game in this seed: forget the places an earlier, unfinished run emptied.</summary>
        public static void ForgetRun(int seed)
        {
            Load();
            if (s_data.runs.RemoveAll(r => r.seed == seed) > 0) Save();
        }

        /// <summary>True when the current run (or an unfinished one in this seed) already took the page lying here.</summary>
        public static bool IsTaken(int seed, long spot)
        {
            Load();
            var run = FindRun(seed);
            return run != null && run.spots.Contains(spot);
        }

        /// <summary>Picks up the page lying at a place: into the journal, and the place stays empty.</summary>
        public static void Collect(int seed, long spot, FieldNote note)
        {
            if (note == null) return;
            Load();
            var run = FindRun(seed);
            if (run == null)
            {
                run = new RunRecord { seed = seed };
                s_data.runs.Add(run);
                while (s_data.runs.Count > KeptRuns) s_data.runs.RemoveAt(0);
            }
            if (!run.spots.Contains(spot)) run.spots.Add(spot);
            if (s_found.Add(note.id))
            {
                s_data.found.Add(note.id);
                s_collected.Add(note);
            }
            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Local pages take precedence over travelling pages, in catalogue order within each
        /// group. Only offer pages unlocked here, with a picture and not already shown
        /// at another place (<paramref name="reserved"/>). Null while the unlocked pages are
        /// all read but deeper ones remain. Once every page with a picture is read, places
        /// show read pages again, chosen by <paramref name="spot"/>.
        /// </summary>
        public static FieldNote Next(int depth, ICollection<string> reserved = null, long spot = 0,
            LandKind? land = null) =>
            Choose(NoteCatalog.Entries, Contains, NoteCatalog.HasPicture, depth, reserved, spot, land);

        /// <summary><see cref="Next"/> over any catalogue; pure, for tests.</summary>
        public static FieldNote Choose(IReadOnlyList<FieldNote> catalog, Func<FieldNote, bool> isRead,
            Func<FieldNote, bool> hasPicture, int depth, ICollection<string> reserved, long spot,
            LandKind? land = null)
        {
            depth = Mathf.Max(0, depth);
            string regionLand = land?.ToString();
            if (regionLand != null)
            {
                for (int i = 0; i < catalog.Count; i++)
                {
                    var local = catalog[i];
                    if (local.land == regionLand && local.depth <= depth && !isRead(local)
                        && (reserved == null || !reserved.Contains(local.id)) && hasPicture(local))
                        return local;
                }
            }
            bool unreadLeft = false;
            int unlocked = 0;
            for (int i = 0; i < catalog.Count; i++)
            {
                var note = catalog[i];
                if (!hasPicture(note)) continue;
                bool read = isRead(note);
                unreadLeft |= !read;
                if (!note.AvailableAt(depth, regionLand)) continue;
                unlocked++;
                if (!read && (reserved == null || !reserved.Contains(note.id))) return note;
            }
            if (unreadLeft || unlocked == 0) return null;

            // Everything has been read: let the places hold old pages again.
            uint hash = unchecked((uint)(spot ^ (spot >> 32)) * 0x9E3779B9u);
            int start = (int)(hash % (uint)unlocked);
            for (int k = 0; k < unlocked; k++)
            {
                int wanted = (start + k) % unlocked, seen = 0;
                for (int i = 0; i < catalog.Count; i++)
                {
                    var note = catalog[i];
                    if (!note.AvailableAt(depth, regionLand) || !hasPicture(note)) continue;
                    if (seen++ != wanted) continue;
                    if (reserved == null || !reserved.Contains(note.id)) return note;
                    break;
                }
            }
            return null;
        }

        /// <summary>Reads the journal from disk again.</summary>
        public static void Reload()
        {
            s_data = null;
            Load();
            Changed?.Invoke();
        }

        private static RunRecord FindRun(int seed)
        {
            Load();
            foreach (var run in s_data.runs)
                if (run.seed == seed) return run;
            return null;
        }

        private static void Load()
        {
            if (s_data != null) return;
            s_data = null;
            string path = StoragePath;
            try
            {
                if (File.Exists(path)) s_data = JsonUtility.FromJson<Data>(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Journal at {path} could not be read and is kept aside: {e.Message}");
                try { File.Copy(path, path + ".bad", true); } catch (IOException) { }
            }
            s_data ??= new Data();
            s_data.found ??= new List<string>();
            s_data.runs ??= new List<RunRecord>();
            s_collected.Clear();
            s_found.Clear();
            foreach (var id in s_data.found)
            {
                var note = NoteCatalog.Find(id);
                if (note != null && s_found.Add(id)) s_collected.Add(note);
            }
        }

        private static void Save()
        {
            string path = StoragePath;
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(s_data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temporary, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Journal could not be written to {path}: {e.Message}");
            }
        }
    }
}
