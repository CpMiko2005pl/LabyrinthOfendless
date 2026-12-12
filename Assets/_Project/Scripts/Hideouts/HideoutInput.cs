using LabyrinthOfEndless.Notes;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Hideouts
{
    /// <summary>When E at a hideout door or in its room counts: not paused, no note or journal open, alive.</summary>
    public static class HideoutInput
    {
        public static bool Allowed(bool hasPlayer, bool controlEnabled, bool dead, float timeScale, bool readerHandlesInput)
        {
            return hasPlayer && controlEnabled && !dead && timeScale > 0f && !readerHandlesInput;
        }

        public static bool Allowed(PlayerCharacter player)
        {
            return Allowed(player != null, player != null && player.ControlEnabled, player == null || player.Health.IsDead,
                Time.timeScale, JournalReader.HandlesMenuInput);
        }
    }
}
