namespace LabyrinthOfEndless.Entity
{
    /// <summary>Where an Ono episode stands.</summary>
    public enum OnoPhase
    {
        /// <summary>No episode: the director only waits for the night and rolls its dice.</summary>
        Dormant,

        /// <summary>The signs come first: silence, fog, fires burning low. Nothing can be seen yet.</summary>
        Announcing,

        /// <summary>The figure stands in the world and closes in whenever it is not watched.</summary>
        Stalking,

        /// <summary>It has lost the player or the dawn has come: it goes the moment nobody watches it.</summary>
        Withdrawing
    }
}
