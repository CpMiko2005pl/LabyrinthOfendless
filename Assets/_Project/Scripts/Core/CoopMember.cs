namespace LabyrinthOfEndless.Core
{
    /// <summary>One person in a shared game, for the lobby and the pause screen.</summary>
    public readonly struct CoopMember
    {
        public CoopMember(byte id, string name, bool isLocal, int pingMilliseconds)
        {
            Id = id;
            Name = name;
            IsLocal = isLocal;
            PingMilliseconds = pingMilliseconds;
        }

        /// <summary>0 is the host. The same number as <see cref="IWorldPlayer.PlayerId"/>.</summary>
        public byte Id { get; }

        /// <summary>The name the person typed.</summary>
        public string Name { get; }

        public bool IsLocal { get; }

        /// <summary>There and back to the host; -1 while unknown or for the host itself.</summary>
        public int PingMilliseconds { get; }
    }
}
