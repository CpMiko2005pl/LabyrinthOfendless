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

        /// <summary>Wipes the marks of the given regions; returns how many marks went.</summary>
        public static int Forget(ChalkMarks marks, IReadOnlyList<Vector2Int> regions)
        {
            if (marks == null || regions == null || regions.Count == 0)
            {
                return 0;
            }

            bool any = false;
            for (int i = 0; i < regions.Count && !any; i++)
            {
                any = marks.In(regions[i]).Count > 0;
            }

            if (!any)
            {
                return 0;
            }

            // ChalkMarks has no way to drop one region, so the rest are put back after a clear.
            var kept = new List<KeyValuePair<Vector2Int, ChalkMark>>(marks.Count);
            var gone = new HashSet<Vector2Int>(regions);
            int before = marks.Count;
            foreach (Vector2Int region in marks.Regions)
            {
                if (gone.Contains(region))
                {
                    continue;
                }

                IReadOnlyList<ChalkMark> list = marks.In(region);
                for (int i = 0; i < list.Count; i++)
                {
                    kept.Add(new KeyValuePair<Vector2Int, ChalkMark>(region, list[i]));
                }
            }

            marks.Clear();
            for (int i = 0; i < kept.Count; i++)
            {
                marks.Add(kept[i].Key, kept[i].Value);
            }

            return before - marks.Count;
        }
    }
}
