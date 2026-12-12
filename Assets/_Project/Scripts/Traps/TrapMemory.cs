using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Traps
{
    /// <summary>
    /// What became of the bell lines in this run: hunter lines the player took down (by stable
    /// id), lines the player set again, and how many the player carries. Forgotten when the
    /// player spawns again (a new run, or a restored save, which does not keep lines).
    /// </summary>
    public static class TrapMemory
    {
        /// <summary>How many rolled-up lines the player can carry.</summary>
        public const int MaxCarried = 3;

        private static readonly HashSet<long> s_removed = new HashSet<long>();
        private static readonly List<TrapSite> s_placed = new List<TrapSite>();

        /// <summary>Raised when a line is taken or set.</summary>
        public static event Action Changed;

        /// <summary>Rolled-up lines the player carries.</summary>
        public static int Carried { get; private set; }

        /// <summary>Lines the player set, wherever they are; shown while their region is loaded.</summary>
        public static IReadOnlyList<TrapSite> Placed => s_placed;

        /// <summary>True when the hunters' line with this id was taken down in this run.</summary>
        public static bool IsRemoved(long id)
        {
            return s_removed.Contains(id);
        }

        public static bool IsPlaced(long id)
        {
            return IndexOfPlaced(id) >= 0;
        }

        /// <summary>Takes a line down and rolls it up; false when the player cannot carry another.</summary>
        public static bool TryTake(TrapSite site, TrapOwner owner)
        {
            if (Carried >= MaxCarried)
            {
                return false;
            }

            if (owner == TrapOwner.Hunters)
            {
                s_removed.Add(site.Id);
            }
            else
            {
                int index = IndexOfPlaced(site.Id);
                if (index < 0)
                {
                    return false;
                }

                s_placed.RemoveAt(index);
            }

            Carried++;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Sets a carried line across a passage; false without a line or when one is there already.</summary>
        public static bool TrySet(TrapSite site)
        {
            if (Carried <= 0 || IsPlaced(site.Id))
            {
                return false;
            }

            s_placed.Add(site);
            Carried--;
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// The Shift rebuilt these regions: lines the player set there stood in the old layout and
        /// are gone with it. Returns how many were lost.
        /// </summary>
        public static int ForgetRegions(IReadOnlyList<Vector2Int> regions)
        {
            if (regions == null || regions.Count == 0)
            {
                return 0;
            }

            int lost = 0;
            for (int i = s_placed.Count - 1; i >= 0; i--)
            {
                for (int r = 0; r < regions.Count; r++)
                {
                    if (s_placed[i].Region == regions[r])
                    {
                        s_placed.RemoveAt(i);
                        lost++;
                        break;
                    }
                }
            }

            if (lost > 0)
            {
                Changed?.Invoke();
            }

            return lost;
        }

        /// <summary>Forgets everything (a new run).</summary>
        public static void Reset()
        {
            s_removed.Clear();
            s_placed.Clear();
            Carried = 0;
            Changed?.Invoke();
        }

        private static int IndexOfPlaced(long id)
        {
            for (int i = 0; i < s_placed.Count; i++)
            {
                if (s_placed[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_removed.Clear();
            s_placed.Clear();
            Carried = 0;
            Changed = null;
        }
    }
}
