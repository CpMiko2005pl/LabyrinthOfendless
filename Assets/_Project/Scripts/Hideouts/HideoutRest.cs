using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Save;
using UnityEngine;

namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>
    /// Inside a barred hideout, holding E while looking away from the door rests:
    /// a little health, dawn, and a checkpoint.
    /// </summary>
    public sealed class HideoutRest : MonoBehaviour
    {
        private static HideoutRest s_instance;
        private float _held;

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
            PlayerCharacter player = PlayerCharacter.Instance;
            HideoutDoor door = FindRestDoor(player);
            if (door == null || !InteractKey.IsPressed)
            {
                _held = 0f;
                return;
            }

            _held += Time.deltaTime;
            if (_held < HideoutRestRules.HoldSeconds)
            {
                return;
            }

            _held = 0f;
            player.Health.Heal(HideoutRestRules.HealAmount);
            Atmosphere.RequestTime(Atmosphere.TimePreset.Dawn);
            GameSave save = HideoutCheckpoint.Capture(player, door.HideoutId);
            GameSaveFile.Write(GameSaveFile.DefaultPath, save);
        }

        private static HideoutDoor FindRestDoor(PlayerCharacter player)
        {
            if (player == null || !player.ControlEnabled || player.Health.IsDead)
            {
                return null;
            }

            Vector3 feet = player.transform.position;
            IReadOnlyList<HideoutDoor> doors = HideoutDoor.All;
            for (int i = 0; i < doors.Count; i++)
            {
                HideoutDoor door = doors[i];
                if (door == null || door.State != HideoutDoorState.Barred || door.PlayerIsLooking)
                {
                    continue;
                }

                if (HideoutRestRules.IsInside(door.transform.position, door.transform.forward, feet))
                {
                    return door;
                }
            }

            return null;
        }
    }
}
