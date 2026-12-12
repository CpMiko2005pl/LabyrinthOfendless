using LabyrinthOfEndless.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// Creates the player at the world's spawn point whenever a world becomes ready in the
    /// Labyrinth scene, and removes it when that world is torn down.
    /// </summary>
    public static class PlayerBootstrap
    {
        // The scene starts empty. Keep one listener through the menu and asynchronous
        // world generation, then move it with the player camera for spatial audio.
        private static AudioListener s_loadingListener;

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == GameScenes.Labyrinth && s_loadingListener == null && PlayerCharacter.Instance == null)
                s_loadingListener = new GameObject("Menu and loading audio").AddComponent<AudioListener>();
        }

        internal static void AttachListener(Transform camera)
        {
            if (s_loadingListener == null)
            {
                camera.gameObject.AddComponent<AudioListener>();
                return;
            }

            s_loadingListener.name = "Player audio";
            s_loadingListener.transform.SetParent(camera, false);
            s_loadingListener = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
            WorldEvents.Unloaded -= OnWorldUnloaded;
            WorldEvents.Unloaded += OnWorldUnloaded;
            WorldEvents.OriginShifted -= OnOriginShifted;
            WorldEvents.OriginShifted += OnOriginShifted;
        }

        // The world re-centres itself on the player's region; the player moves with it.
        private static void OnOriginShifted(Vector3 offset)
        {
            if (PlayerCharacter.Instance != null)
            {
                PlayerCharacter.Instance.Motor.Shift(offset);
            }
        }

        private static void OnWorldReady(IWorld world)
        {
            if (!GameScenes.IsLabyrinthActive)
            {
                return;
            }

            if (PlayerCharacter.Instance != null)
            {
                PlayerCharacter.Instance.PlaceAt(world.PlayerSpawnPosition, world.PlayerSpawnRotation);
                return;
            }

            PlayerCharacter.Spawn(world.PlayerSpawnPosition, world.PlayerSpawnRotation);
        }

        private static void OnWorldUnloaded()
        {
            if (PlayerCharacter.Instance != null)
            {
                // The world goes away but the scene may stay: take the listener off the dying
                // camera so the menu keeps exactly one.
                AudioListener listener = PlayerCharacter.Instance.GetComponentInChildren<AudioListener>();
                if (listener != null && s_loadingListener == null)
                {
                    listener.transform.SetParent(null, false);
                    listener.name = "Menu and loading audio";
                    s_loadingListener = listener;
                }

                Object.Destroy(PlayerCharacter.Instance.gameObject);
            }
        }
    }
}
