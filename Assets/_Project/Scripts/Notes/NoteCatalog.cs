using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Notes
{
    /// <summary>
    /// The story pages in the order they are meant to be found, and their pictures. A page
    /// whose picture is missing from <c>Resources/Notes/</c> is never placed in the world;
    /// it starts appearing as soon as the picture file is added, without code changes.
    /// </summary>
    public static class NoteCatalog
    {
        [Serializable]
        private sealed class Catalog { public FieldNote[] entries = Array.Empty<FieldNote>(); }

        private static FieldNote[] s_entries;
        private static readonly Dictionary<string, Texture2D> s_pictures = new();
        private static readonly Dictionary<string, FieldNote> s_byId = new();

        /// <summary>Every page in discovery order: shallow pages first, then by catalogue order.</summary>
        public static IReadOnlyList<FieldNote> Entries
        {
            get
            {
                if (s_entries == null)
                {
                    var asset = Resources.Load<TextAsset>("Notes/catalog");
                    s_entries = asset != null ? JsonUtility.FromJson<Catalog>(asset.text).entries : Array.Empty<FieldNote>();
                    s_byId.Clear();
                    foreach (var note in s_entries) s_byId[note.id] = note;
                }
                return s_entries;
            }
        }

        public static int Count => Entries.Count;

        public static FieldNote Find(string id)
        {
            _ = Entries;
            return id != null && s_byId.TryGetValue(id, out var note) ? note : null;
        }

        /// <summary>The picture of the written page, or null while it has not been made yet.</summary>
        public static Texture2D Picture(FieldNote note)
        {
            if (note == null) return null;
            if (!s_pictures.TryGetValue(note.id, out var picture) || picture == null)
            {
                picture = Resources.Load<Texture2D>(note.PicturePath);
                // Missing pictures are not cached, so a file added later is found.
                if (picture != null) s_pictures[note.id] = picture;
            }
            return picture;
        }

        public static bool HasPicture(FieldNote note) => Picture(note) != null;

        /// <summary>Width over height of the page picture; 1.5 when there is none.</summary>
        public static float Aspect(FieldNote note)
        {
            var picture = Picture(note);
            return picture != null && picture.height > 0 ? (float)picture.width / picture.height : 1.5f;
        }
    }
}
