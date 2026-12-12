using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Shift
{
    /// <summary>
    /// Wires the Shift (<see cref="WorldShifts"/>) to what the Maze assembly may not see: a chase
    /// holds the walls still, and the warning is heard as grinding stone (<see cref="ShiftRumble"/>).
    /// It lives in an assembly of its own because Enemies and Audio already reference Maze.
    /// </summary>
    public static class ShiftBridge
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            WorldShifts.Holding = IsChased;
            WorldEvents.ShiftComing -= OnShiftComing;
            WorldEvents.ShiftComing += OnShiftComing;
            WorldEvents.Shifted -= OnShifted;
            WorldEvents.Shifted += OnShifted;
        }

        /// <summary>True while an enemy runs after the player or strikes at them.</summary>
        public static bool IsChased()
        {
            IReadOnlyList<EnemyCharacter> enemies = EnemyCharacter.All;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyCharacter enemy = enemies[i];
                if (enemy == null || enemy.IsDead || enemy.Brain == null || !enemy.Brain.IsPlayerFocused)
                {
                    continue;
                }

                EnemyState state = enemy.Brain.State;
                if (state == EnemyState.Chase || state == EnemyState.Attack)
                {
                    return true;
                }
            }

            return false;
        }

        private static void OnShiftComing(float seconds)
        {
            ShiftRumble.Begin(seconds);
        }

        private static void OnShifted(IReadOnlyList<Vector2Int> regions)
        {
            ShiftRumble.Settle();
        }
    }
}
