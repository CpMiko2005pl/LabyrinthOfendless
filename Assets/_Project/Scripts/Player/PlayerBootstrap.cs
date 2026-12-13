using System.Collections.Generic;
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

        // The first real camera is the player's, and it exists only after the world is ready.
        // Keep a plain black camera until then, so no presented frame of the menu or the
        // loading gap is the engine's "No cameras rendering" text. It is not tagged
        // MainCamera, so Camera.main stays null until the player spawns, exactly as before.
        private static Camera s_loadingCamera;

        internal const string LoadingCameraName = "Menu and loading camera";

        internal static Camera EnsureLoadingCamera()
        {
            if (s_loadingCamera != null) return s_loadingCamera;
            if (PlayerCharacter.Instance != null || Camera.allCamerasCount > 0) return null;

            s_loadingCamera = new GameObject(LoadingCameraName).AddComponent<Camera>();
            s_loadingCamera.clearFlags = CameraClearFlags.SolidColor;
            s_loadingCamera.backgroundColor = Color.black;
            s_loadingCamera.cullingMask = 0;
            s_loadingCamera.depth = -100f;
            return s_loadingCamera;
        }

        internal static void DropLoadingCamera()
        {
            if (s_loadingCamera == null) return;
            // Edit Mode tests call this too, and there Destroy is not allowed.
            if (Application.isPlaying) Object.Destroy(s_loadingCamera.gameObject);
            else Object.DestroyImmediate(s_loadingCamera.gameObject);
            s_loadingCamera = null;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != GameScenes.Labyrinth) return;
            if (s_loadingListener == null && PlayerCharacter.Instance == null)
                s_loadingListener = new GameObject("Menu and loading audio").AddComponent<AudioListener>();
            EnsureLoadingCamera();
            // While this black camera is the only thing that can be presented, create
            // the shader variants the deep lands would otherwise create mid-frame.
            ShaderWarmup.WarmUpPreloaded();
        }

        internal static void AttachListener(Transform camera)
        {
            DropLoadingCamera();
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

        // The world re-centres itself on the player's region; every body moves with it (co-op:
        // remote bodies too, until the network places them again from absolute positions).
        private static void OnOriginShifted(Vector3 offset)
        {
            IReadOnlyList<PlayerCharacter> players = PlayerCharacter.All;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i] != null)
                {
                    players[i].Motor.Shift(offset);
                }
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
