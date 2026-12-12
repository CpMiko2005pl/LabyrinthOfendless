namespace LabyrinthOfEndless.Notes
{
    /// <summary>Where in a region a page may lie.</summary>
    public enum NoteSiteKind
    {
        /// <summary>A dead end meant for loot.</summary>
        DeadEnd = 0,

        /// <summary>Beside a blanket in a camp.</summary>
        Camp = 1,

        /// <summary>Beside a skull or a heap of bones.</summary>
        Bones = 2,
    }
}
