using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Save;
using UnityEngine;

namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>
    /// Inside a barred hideout, holding E while looking away from the door rests:
    /// a little health, dawn, and a checkpoint. Once per visit (<see cref="HideoutRestGate"/>).
    /// </summary>
    public sealed class HideoutRest : MonoBehaviour
    {
        private static HideoutRest s_instance;
        private readonly HideoutRestGate _gate = new HideoutRestGate();

        // One host for the whole session: "Nowa próba" reloads the scene, which would destroy a
        // scene object, and nothing runs AfterSceneLoad again.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (s_instance != null)
            {
                return;
            }

            var host = new GameObject("Hideout Rest");
            DontDestroyOnLoad(host);
            s_instance = host.AddComponent<HideoutRest>();
        }

        private void Update()
        {
            long continued = SaveContinue.TakeContinuedHideout();
            if (continued != 0)
            {
                _gate.MarkSpent(continued);
            }

            PlayerCharacter player = PlayerCharacter.Instance;
            HideoutDoor door = FindRoomDoor(player);
            bool canRest = door != null && door.State == HideoutDoorState.Barred && !door.PlayerIsLooking
                && HideoutInput.Allowed(player);
            if (!_gate.Tick(door != null ? door.HideoutId : 0, canRest, InteractKey.WasPressed, InteractKey.IsPressed, Time.deltaTime))
            {
                return;
            }

            // The save goes to disk before anything is granted: a refused write leaves the
            // health, the dawn and the spent rest exactly as they were, and the player only
            // gets one short line and can rest again.
            GameSave save = HideoutCheckpoint.Capture(player, door.HideoutId);
            save.Health = Mathf.Min(player.Health.Max, player.Health.Current + HideoutRestRules.HealAmount);
            if (!GameSaveFile.TryWrite(GameSaveFile.DefaultPath, save))
            {
                _gate.UnmarkSpent(door.HideoutId);
                if (player.TryGetComponent<PlayerSupplies>(out PlayerSupplies supplies))
                {
                    supplies.ShowMessage("Zapis nie powiódł się — odpoczynek nie został zużyty.");
                }

                return;
            }

            player.Health.Heal(HideoutRestRules.HealAmount);
            Atmosphere.RequestTime(Atmosphere.TimePreset.Dawn);
        }

        // The door of the room the player stands in, whatever its state (a pause must not end the visit).
        private static HideoutDoor FindRoomDoor(PlayerCharacter player)
        {
            if (player == null)
            {
                return null;
            }

            Vector3 feet = player.transform.position;
            IReadOnlyList<HideoutDoor> doors = HideoutDoor.All;
            for (int i = 0; i < doors.Count; i++)
            {
                HideoutDoor door = doors[i];
                if (door != null && HideoutRestRules.IsInside(door.transform.position, door.transform.forward, feet))
                {
                    return door;
                }
            }

            return null;
        }
    }
}
