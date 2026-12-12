using System;
using LabyrinthOfEndless.Captives;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.UI;
using LabyrinthOfEndless.Vignettes;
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

        private static long s_continuedHideout;

        /// <summary>The hideout a run was just continued in (once), or 0. Its room counts as rested in.</summary>
        public static long TakeContinuedHideout()
        {
            long id = s_continuedHideout;
            s_continuedHideout = 0;
            return id;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            MainMenu.HasSave = () => GameSaveFile.Probe(GameSaveFile.DefaultPath) == SaveFileState.Readable;
            MainMenu.SaveDamaged = () => GameSaveFile.Probe(GameSaveFile.DefaultPath) == SaveFileState.Damaged;
            MainMenu.ContinueGame = Continue;
            MainMenu.ContinuedDailySeed = () => s_pending?.DailySeed;
            PlayerSupplies.FieldCreated -= HideoutCheckpoint.OnLootFieldCreated;
            PlayerSupplies.FieldCreated += HideoutCheckpoint.OnLootFieldCreated;
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
        }

        // The world starts only after the save has been read whole.
        private static bool Continue()
        {
            if (!GameSaveFile.TryRead(GameSaveFile.DefaultPath, out GameSave save))
            {
                Debug.LogWarning("[Save] The save could not be read; nothing was started.");
                return false;
            }

            MazeWorld.SeedOverride = save.Seed;
            // The regions come back at the versions the Shift had left them at.
            WorldShifts.Restore(HideoutCheckpoint.ShiftOf(save));
            // The head comes back as shaken as it was (a file older than version 7 says clear).
            Core.Sanity.StartAt(save.Sanity);
            EnemyBootstrap.RememberKilled(save.Killed);
            // The vignettes keep the rounds taken and the attempt at the gates (version 8).
            VignetteContinue.Prepare(save.VignetteAmmo, save.GateAttempt);
            // The cages broken open stay broken (version 9); CaptiveField applies them at spawn.
            CaptiveMemory.PrepareContinue(save.OpenedCages);
            s_pending = save;
            s_continuing = true;
            return true;
        }

        private static void OnWorldReady(IWorld world)
        {
            if (!s_continuing)
            {
                EnemyBootstrap.ForgetKilled();
                HideoutCheckpoint.ForgetPendingLoot();
                // A new run starts with clean walls, even in a world of the same seed.
                ChalkMarks.World.Clear();
            }

            s_continuing = false;
            if (s_pending == null || !GameScenes.IsLabyrinthActive)
            {
                return;
            }

            var host = new GameObject("Continue");
            host.AddComponent<ContinuePlacement>().Begin(s_pending);
            s_continuedHideout = s_pending.HideoutId;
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
