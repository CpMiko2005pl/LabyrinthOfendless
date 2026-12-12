using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Creates the <see cref="AtmosphereSystem"/> when the game runs in the Labyrinth scene,
    /// both at startup and when that scene is loaded again (the restart after the player
    /// dies). It does nothing in any other scene. The system exists before the world is
    /// ready, so the placeholder sun of the maze preview never appears.
    /// </summary>
    public static class EnvironmentBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            CreateIfNeeded();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CreateIfNeeded();
        }

        /// <summary>
        /// Creates the atmosphere if the Labyrinth scene is active and none exists yet.
        /// Returns it, or null outside the Labyrinth scene.
        /// </summary>
        public static AtmosphereSystem CreateIfNeeded()
        {
            if (!Application.isPlaying || !GameScenes.IsLabyrinthActive)
            {
                return null;
            }

            if (AtmosphereSystem.Instance != null)
            {
                return AtmosphereSystem.Instance;
            }

            var atmosphereObject = new GameObject(AtmosphereSystem.ObjectName);
            return atmosphereObject.AddComponent<AtmosphereSystem>();
        }
    }
}
