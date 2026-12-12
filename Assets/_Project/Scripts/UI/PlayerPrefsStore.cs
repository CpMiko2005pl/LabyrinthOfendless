using UnityEngine;

namespace LabyrinthOfEndless.UI
{
    /// <summary>The per-profile store of the game: <see cref="PlayerPrefs"/>.</summary>
    public sealed class PlayerPrefsStore : ISettingsStore
    {
        public static readonly PlayerPrefsStore Instance = new PlayerPrefsStore();

        public bool Has(string key) => PlayerPrefs.HasKey(key);

        public int GetInt(string key, int fallback) => PlayerPrefs.GetInt(key, fallback);

        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);

        public void Delete(string key) => PlayerPrefs.DeleteKey(key);

        public void Save() => PlayerPrefs.Save();
    }
}
