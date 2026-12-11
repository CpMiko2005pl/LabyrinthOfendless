using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>Loads a tuning asset from Resources, or creates an instance with the defaults written in code.</summary>
    internal static class SettingsAsset
    {
        /// <summary><paramref name="isNewInstance"/> tells the caller it owns the instance and should destroy it.</summary>
        public static T LoadOrDefault<T>(string resourceName, out bool isNewInstance) where T : ScriptableObject
        {
            var settings = Resources.Load<T>(resourceName);
            isNewInstance = settings == null;
            if (isNewInstance)
            {
                settings = ScriptableObject.CreateInstance<T>();
                settings.name = resourceName + " (defaults)";
                settings.hideFlags = HideFlags.DontSave;
            }

            return settings;
        }
    }
}
