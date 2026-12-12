using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Notes
{
    public static class NoteJournal
    {
        [Serializable]
        private sealed class Catalog { public FieldNote[] entries = Array.Empty<FieldNote>(); }

        private const string Prefix = "Labyrinth.Journal.1.";
        private static FieldNote[] s_entries;
        public static IReadOnlyList<FieldNote> Entries => s_entries ??=
            JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("Notes/catalog").text).entries;

        public static bool Contains(FieldNote note) => PlayerPrefs.HasKey(Prefix + note.id);
        public static bool Taken(int seed, long spot) => PlayerPrefs.HasKey(SpotKey(seed, spot));
        private static string SpotKey(int seed, long spot) => $"{Prefix}spot.{seed}.{spot}";

        public static int Count
        {
            get
            {
                int count = 0;
                foreach (var note in Entries)
                    if (Contains(note)) count++;
                return count;
            }
        }

        // At a new depth give the most recently unlocked voices priority. Exhausted
        // bands yield to earlier missed pages, including on a later expedition.
        public static FieldNote Next(int depth)
        {
            FieldNote best = null;
            foreach (var note in Entries)
                if (note.depth <= Mathf.Max(0, depth) && !Contains(note) &&
                    (best == null || best.depth < note.depth)) best = note;
            return best;
        }

        internal static void Collect(int seed, long spot, FieldNote note)
        {
            PlayerPrefs.SetInt(Prefix + note.id, 1);
            PlayerPrefs.SetInt(SpotKey(seed, spot), 1);
            PlayerPrefs.Save();
        }
    }
}
