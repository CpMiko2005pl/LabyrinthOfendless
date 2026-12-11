namespace LabyrinthOfEndless.Weapons
{
    /// <summary>Supplies the pistol's input once per frame. The game reads the Input System; tests can use their own.</summary>
    public interface IPistolInputSource
    {
        PistolInputFrame Read();
    }
}
