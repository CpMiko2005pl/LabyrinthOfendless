using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Weapons
{
    /// <summary>Puts the pistol in the hand of every new player (DESIGN.md 4.2: it is there from the first second).</summary>
    public static class WeaponsBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            PlayerCharacter.Spawned -= OnPlayerSpawned;
            PlayerCharacter.Spawned += OnPlayerSpawned;

            if (PlayerCharacter.Instance != null && PlayerCharacter.Instance.GetComponent<PistolController>() == null)
            {
                OnPlayerSpawned(PlayerCharacter.Instance);
            }
        }

        private static void OnPlayerSpawned(PlayerCharacter player)
        {
            PistolController.Equip(player);
        }
    }
}
