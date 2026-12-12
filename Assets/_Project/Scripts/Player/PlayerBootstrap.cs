using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Player
{
    /// <summary>
    /// Creates the player at the world's spawn point whenever a world becomes ready in the
    /// Labyrinth scene, and removes it when that world is torn down.
    /// </summary>
    public static class PlayerBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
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
                Object.Destroy(PlayerCharacter.Instance.gameObject);
            }
        }
    }
}
