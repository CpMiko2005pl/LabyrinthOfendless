using System.Collections.Generic;
using LabyrinthOfEndless.UI;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    /// <summary>A settings store in memory, so tests never touch the real PlayerPrefs.</summary>
    internal sealed class MemorySettingsStore : ISettingsStore
    {
        private readonly Dictionary<string, int> _values = new Dictionary<string, int>();

        public bool Has(string key) => _values.ContainsKey(key);

        public int GetInt(string key, int fallback) => _values.TryGetValue(key, out int value) ? value : fallback;

        public void SetInt(string key, int value) => _values[key] = value;

        public void Delete(string key) => _values.Remove(key);

        public void Save()
        {
        }
    }
}
