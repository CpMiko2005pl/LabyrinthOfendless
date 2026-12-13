using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// Every run starts at normal speed. Time.timeScale lives in the project settings, so a pause left
    /// behind in the editor (a menu, a script that froze a frame for a screenshot) can be saved there
    /// and would start every later Play Mode session, smoke test and build frozen.
    /// </summary>
    public static class TimeScaleGuard
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnStart()
        {
            if (Time.timeScale != 1f)
            {
                Debug.LogWarning($"Time.timeScale was {Time.timeScale} at start (saved in ProjectSettings/TimeManager.asset); reset to 1.");
                Time.timeScale = 1f;
            }
        }
    }
}
