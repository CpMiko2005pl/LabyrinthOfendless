namespace LabyrinthOfEndless.Traps
{
    /// <summary>Who stretched a bell line, and so who walks through it unharmed.</summary>
    public enum TrapOwner
    {
        /// <summary>Set by a hunting band near its camp; the Lost and the player trip it.</summary>
        Hunters = 0,

        /// <summary>Taken and set again by the player; only enemies trip it.</summary>
        Player = 1,
    }
}
