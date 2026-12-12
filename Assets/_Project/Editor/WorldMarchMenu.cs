using LabyrinthOfEndless.Maze.Runtime;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor
{
    /// <summary>
    /// Menu entries of the march test (<see cref="WorldMarch"/>). An entry enters Play Mode
    /// if need be, waits for the world and sends the player along the main routes toward the
    /// Beacon. The report goes to the Console and to Logs/world-march-last.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class WorldMarchMenu
    {
        public const float SprintSpeed = 6f;

        private const string SpeedKey = "LabyrinthOfEndless.WorldMarch.Speed";
        private const string RegionsKey = "LabyrinthOfEndless.WorldMarch.Regions";

        static WorldMarchMenu()
        {
            if (SessionState.GetInt(RegionsKey, 0) > 0)
            {
                EditorApplication.update -= BeginWhenReady;
                EditorApplication.update += BeginWhenReady;
            }
        }

        [MenuItem("Tools/Labyrinth/March Test/12 regions at sprint speed (about 27 min)", priority = 40)]
        public static void MarchAtSprintSpeed()
        {
            Run(SprintSpeed, 12);
        }

        [MenuItem("Tools/Labyrinth/March Test/12 regions at 3x sprint speed (about 9 min)", priority = 41)]
        public static void MarchFast()
        {
            Run(SprintSpeed * 3f, 12);
        }

        [MenuItem("Tools/Labyrinth/March Test/2 regions at sprint speed (about 5 min)", priority = 42)]
        public static void MarchShort()
        {
            Run(SprintSpeed, 2);
        }

        [MenuItem("Tools/Labyrinth/March Test/Stop and report", priority = 60)]
        public static void Stop()
        {
            SessionState.EraseInt(RegionsKey);
            if (WorldMarch.Active != null)
            {
                WorldMarch.Active.Abort();
            }
        }

        /// <summary>Starts a march at the given speed through the given number of regions; enters Play Mode first if need be.</summary>
        public static string Run(float speed, int regions)
        {
            SessionState.SetFloat(SpeedKey, speed);
            SessionState.SetInt(RegionsKey, regions);
            EditorApplication.update -= BeginWhenReady;
            EditorApplication.update += BeginWhenReady;
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = true;
            }

            return $"march requested: {regions} regions at {speed} m/s";
        }

        private static void BeginWhenReady()
        {
            int regions = SessionState.GetInt(RegionsKey, 0);
            if (regions <= 0)
            {
                EditorApplication.update -= BeginWhenReady;
                return;
            }

            if (!EditorApplication.isPlaying || MazeWorld.Instance == null || !MazeWorld.Instance.IsReady)
            {
                return;
            }

            // The player appears a moment after the world is ready.
            if (Camera.main == null || Time.timeSinceLevelLoad < 1f)
            {
                return;
            }

            EditorApplication.update -= BeginWhenReady;
            SessionState.EraseInt(RegionsKey);
            WorldMarch.Begin(SessionState.GetFloat(SpeedKey, SprintSpeed), regions);
        }
    }
}
