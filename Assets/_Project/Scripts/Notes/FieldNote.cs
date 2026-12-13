using System;

namespace LabyrinthOfEndless.Notes
{
    /// <summary>
    /// One page of the story as the catalogue (<c>Resources/Notes/catalog.json</c>) lists it.
    /// <see cref="page"/> names the picture of the written page in <c>Resources/Notes/</c>;
    /// <see cref="depth"/> is the region depth from which the page may be found.
    /// </summary>
    [Serializable]
    public sealed class FieldNote
    {
        public string id;
        public string page;
        public string title;
        public string author;
        public string body;
        public int depth;
        // Optional LandKind name. The original pages travel with the player across lands.
        public string land;

        public bool AvailableAt(int regionDepth, string regionLand) =>
            depth <= regionDepth && (string.IsNullOrEmpty(land) || land == regionLand);

        /// <summary>Resources path of the page picture; falls back to the id when the catalogue names none.</summary>
        public string PicturePath => "Notes/" + (string.IsNullOrEmpty(page) ? id : page);
    }
}
