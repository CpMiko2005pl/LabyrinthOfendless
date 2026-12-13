namespace LabyrinthOfEndless.Core
{
    /// <summary>Where a shared game stands.</summary>
    public enum CoopPhase
    {
        /// <summary>No shared game: the game is for one player and no network code runs.</summary>
        Off,

        /// <summary>The host's computer is opening the way in; there is no code yet.</summary>
        Opening,

        /// <summary>The joining computer is looking for the host.</summary>
        Joining,

        /// <summary>Waiting in the lobby for the host to start.</summary>
        Lobby,

        /// <summary>In the labyrinth together.</summary>
        Running
    }
}
