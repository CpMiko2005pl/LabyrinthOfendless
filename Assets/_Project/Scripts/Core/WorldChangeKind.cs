namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// What changed in the shared world (co-op, <c>docs/multiplayer.md</c>). Numbers go over the
    /// network: never reuse or renumber one, add new kinds at the end.
    /// </summary>
    public enum WorldChangeKind : byte
    {
        None = 0,

        /// <summary>A loot place was emptied. Id: the loot spot (<c>WorldSpot.Id</c>).</summary>
        LootTaken = 1,

        /// <summary>A field note was picked up. Id: the note site; Text: the note's id.</summary>
        NoteTaken = 2,

        /// <summary>A hideout door moved. Id: the hideout spot; Value: <c>HideoutDoorState</c> (0 closed, 1 open, 2 barred); Player -1: an enemy pushed it.</summary>
        HideoutDoor = 3,

        /// <summary>A bell line changed. Id: the trap site; Value: <c>TrapChangeValue</c> numbers (0 rang, 1 disarmed and taken).</summary>
        Trap = 4,

        /// <summary>A grate or a collapse changed. Id: the barrier site; Value: 0 lifted, 1 shut, 2 collapsed; Local: the side it was shut from.</summary>
        Barrier = 5,

        /// <summary>A cage was opened. Id: the cage site.</summary>
        CageOpened = 6,

        /// <summary>A trade was made. Id: the trader; Value: the offer index.</summary>
        TraderDeal = 7,

        /// <summary>The labyrinth shifted. Value: shifts so far; Text: the rebuilt regions with their new versions, "x,y,v;x,y,v".</summary>
        Shift = 8,

        /// <summary>The clock was set. Value: time of day × 1 000 000 (0 midnight, 500 000 noon).</summary>
        Clock = 9,

        /// <summary>The weather was ordered. Value: <c>Atmosphere.WeatherPreset</c>.</summary>
        Weather = 10,

        /// <summary>The 20 s warning before a Shift began on the host.</summary>
        ShiftWarning = 11,
    }
}
