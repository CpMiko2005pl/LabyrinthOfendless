using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    /// <summary>
    /// Gives the player in a labyrinth a <see cref="BloodTrailSystem"/>, so a wound leaves the
    /// trail the hunters follow (<see cref="BloodTrailScent"/>).
    /// </summary>
    public static class BloodTrailBootstrap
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
                BloodTrailSystem.Attach(player.Health, player.transform);
            }
        }
    }
}
