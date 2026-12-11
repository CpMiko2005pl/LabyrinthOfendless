namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// Supplies the player's input once per frame. The game reads the Input System; tests and
    /// scripted sequences can drive the player through their own source.
    /// </summary>
    public interface IPlayerInputSource
    {
        PlayerInputFrame Read(float deltaTime);
    }
}
