namespace LabyrinthOfEndless.Footprints
{
    /// <summary>Who left a print. Only the player is tracked from prints; the rest is for the look and for the player reading a trail.</summary>
    public enum FootprintWalker
    {
        Player = 0,
        Lost = 1,
        Hunter = 2,
        Cultist = 3,
    }

    /// <summary>What made the print: a treaded boot sole or a bare foot. Columns of the atlas.</summary>
    public enum FootprintKind
    {
        Boot = 0,
        Bare = 1,
    }

    /// <summary>Which foot. Rows of one atlas column; feet alternate along a trail.</summary>
    public enum FootSide
    {
        Left = 0,
        Right = 1,
    }
}
