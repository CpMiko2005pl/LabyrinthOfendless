namespace LabyrinthOfEndless.Net.Session
{
    /// <summary>Why a game ended or never began, for the player who was let down.</summary>
    public enum Refusal : byte
    {
        None,
        BadCode,
        WrongSecret,
        WrongVersion,
        Full,
        NotFound,
        NoInternet,
        ConnectionLost,
        HostLeft,
        Removed,
        WorldDiffers,
        TunnelFailed
    }
}
