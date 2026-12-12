namespace LabyrinthOfEndless.UI
{
    /// <summary>Where the player's settings and remembered hints live. The game uses PlayerPrefs; tests use memory.</summary>
    public interface ISettingsStore
    {
        bool Has(string key);

        int GetInt(string key, int fallback);

        void SetInt(string key, int value);

        void Delete(string key);

        void Save();
    }
}
