namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>Why a flock is away from the walls.</summary>
    public enum RavenAway
    {
        None = 0,
        /// <summary>Ono is abroad: the ravens left at the first sign and come back after it has gone.</summary>
        Dread = 1,
        /// <summary>Heavy rain: some flocks shelter elsewhere until it eases.</summary>
        Rain = 2,
        /// <summary>A flock that gathered over a body flew off when the body was gone, and is not coming back.</summary>
        Gone = 3,
    }
}
