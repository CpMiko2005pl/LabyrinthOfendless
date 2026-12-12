using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Save
{
    /// <summary>Removes the checkpoint when the player dies. A dead run cannot be continued.</summary>
    public static class SaveLifetime
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            PlayerCharacter.Spawned -= OnSpawned;
            PlayerCharacter.Spawned += OnSpawned;
        }

        private static void OnSpawned(PlayerCharacter player)
        {
            if (player != null && player.Health != null)
            {
                player.Health.Died += OnDied;
            }
        }

        private static void OnDied(LabyrinthOfEndless.Combat.DamageInfo damage)
        {
            GameSaveFile.Delete(GameSaveFile.DefaultPath);
            EnemyBootstrap.ForgetKilled();
            HideoutCheckpoint.ForgetPendingLoot();
        }
    }
}
