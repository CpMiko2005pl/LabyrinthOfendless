using System;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.UI;
using UnityEngine;

namespace LabyrinthOfEndless.Save
{
    /// <summary>
    /// Wires "Kontynuuj" and, once the world exists, puts the player back in the hideout.
    /// A new run forgets who died last time. Continuing remembers them before the world rebuilds.
    /// </summary>
    public static class SaveContinue
    {
        private static GameSave s_pending;
        private static bool s_continuing;

        /// <summary>Hideouts bars the saved door. Set before the world is ready.</summary>
        public static Action<long> BarSavedDoor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            MainMenu.HasSave = () => GameSaveFile.Exists(GameSaveFile.DefaultPath);
            MainMenu.ContinueGame = Continue;
            PlayerSupplies.FieldCreated -= HideoutCheckpoint.OnLootFieldCreated;
            PlayerSupplies.FieldCreated += HideoutCheckpoint.OnLootFieldCreated;
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
        }

        private static void Continue()
        {
            if (!GameSaveFile.TryRead(GameSaveFile.DefaultPath, out GameSave save))
            {
                return;
            }

            MazeWorld.SeedOverride = save.Seed;
            EnemyBootstrap.RememberKilled(save.Killed);
            s_pending = save;
            s_continuing = true;
        }

        private static void OnWorldReady(IWorld world)
        {
            if (!s_continuing)
            {
                EnemyBootstrap.ForgetKilled();
                HideoutCheckpoint.ForgetPendingLoot();
            }

            s_continuing = false;
            if (s_pending == null || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            var host = new GameObject("Continue");
            host.AddComponent<ContinuePlacement>().Begin(s_pending);
            s_pending = null;
        }
    }

    /// <summary>Holds the player on the saved spot until the floor is there, then bars that door.</summary>
    public sealed class ContinuePlacement : MonoBehaviour
    {
        private GameSave _save;
        private float _wait;

        public void Begin(GameSave save)
        {
            _save = save;
        }

        private void LateUpdate()
        {
            PlayerCharacter player = PlayerCharacter.Instance;
            if (player == null || _save == null)
            {
                return;
            }

            if (_wait == 0f)
            {
                HideoutCheckpoint.ApplyBody(_save, player);
            }

            _wait += Time.deltaTime;
            Vector3 scene = new Vector3(_save.X, _save.Y, _save.Z) - WorldOrigin.Offset;
            player.PlaceAt(scene, Quaternion.Euler(0f, _save.Yaw, 0f));

            SaveContinue.BarSavedDoor?.Invoke(_save.HideoutId);
            bool ground = Physics.Raycast(scene + Vector3.up * 1.5f, Vector3.down, 3f, GameLayers.GroundMask, QueryTriggerInteraction.Ignore);
            if (ground || _wait > 8f)
            {
                Destroy(gameObject);
            }
        }
    }
}
