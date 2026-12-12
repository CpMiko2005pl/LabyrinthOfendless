using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.UI
{
    /// <summary>Shows the HUD for every new player, creating it the first time.</summary>
    public static class HudBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            PlayerCharacter.Spawned -= OnPlayerSpawned;
            PlayerCharacter.Spawned += OnPlayerSpawned;

            if (PlayerCharacter.Instance != null)
            {
                OnPlayerSpawned(PlayerCharacter.Instance);
            }
        }

        private static void OnPlayerSpawned(PlayerCharacter player)
        {
            Hud hud = Hud.Instance != null ? Hud.Instance : Hud.Create();
            hud.Bind(player);
            var menu = hud.GetComponent<RunMenu>();
            if (menu == null) menu = hud.gameObject.AddComponent<RunMenu>();
            menu.Bind(player);
        }
    }
}
