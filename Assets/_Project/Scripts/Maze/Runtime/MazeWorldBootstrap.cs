using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Creates the world when the game runs in the Labyrinth scene, both at startup and when
    /// that scene is loaded again later (a restart). It does nothing in any other scene.
    /// </summary>
    public static class MazeWorldBootstrap
    {
        public const string WorldObjectName = "MazeWorld";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterSceneLoad()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            CreateWorldIfNeeded();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            CreateWorldIfNeeded();
        }

        /// <summary>
        /// Creates the <see cref="MazeWorld"/> object if the Labyrinth scene is active and no
        /// world exists yet. Returns the world, or null outside the Labyrinth scene.
        /// </summary>
        public static MazeWorld CreateWorldIfNeeded()
        {
            if (!Application.isPlaying || !GameScenes.IsLabyrinthActive)
            {
                return null;
            }

            if (MazeWorld.Instance != null)
            {
                return MazeWorld.Instance;
            }

            var worldObject = new GameObject(WorldObjectName);
            return worldObject.AddComponent<MazeWorld>();
        }
    }
}
