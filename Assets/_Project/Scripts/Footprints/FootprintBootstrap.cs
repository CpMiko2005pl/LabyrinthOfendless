using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Footprints
{
    /// <summary>
    /// Gives the player in a labyrinth a <see cref="FootprintSystem"/>, the way
    /// <c>Enemies.BloodTrailBootstrap</c> gives the blood trail: a fresh system and a
    /// fresh, empty ash for every attempt, nothing carried over and nothing saved.
    /// </summary>
    public static class FootprintBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= OnSpawned;
            PlayerCharacter.Spawned += OnSpawned;
        }

        private static void OnSpawned(PlayerCharacter player)
        {
            if (GameScenes.IsLabyrinthActive)
            {
                FootprintSystem.Attach(player);
            }
        }
    }
}
