using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    /// <summary>
    /// The Shift rebuilds regions far behind the player (<see cref="WorldEvents.Shifted"/>): the
    /// walls the chalk was drawn on are gone, and so are the marks. Marks of every other region
    /// stay as they were, in the same order.
    /// </summary>
    public static class ChalkShift
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            WorldEvents.Shifted -= OnShifted;
            WorldEvents.Shifted += OnShifted;
        }

        private static void OnShifted(IReadOnlyList<Vector2Int> regions)
        {
            Forget(ChalkMarks.World, regions);
        }

        /// <summary>Wipes the marks of the given regions; returns how many marks went. One change per region that had any.</summary>
        public static int Forget(ChalkMarks marks, IReadOnlyList<Vector2Int> regions)
        {
            if (marks == null || regions == null)
            {
                return 0;
            }

            int removed = 0;
            for (int i = 0; i < regions.Count; i++)
            {
                removed += marks.RemoveRegion(regions[i]);
            }

            return removed;
        }
    }
}
