using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// What a save keeps of the Shift: the version of every region the run knows, how many
    /// Shifts there have been and how much play is left until the next one.
    /// </summary>
    public sealed class ShiftRecord
    {
        /// <summary>Every known region with its version, sorted by row and then column.</summary>
        public readonly List<KeyValuePair<Vector2Int, int>> Versions = new List<KeyValuePair<Vector2Int, int>>();

        /// <summary>Shifts so far in the run.</summary>
        public int Count;

        /// <summary>Seconds of play until the next Shift falls due.</summary>
        public float SecondsToNext;

        /// <summary>The region of the hideout the save was written in, if any; it never changes.</summary>
        public Vector2Int? SafeRegion;
    }
}
