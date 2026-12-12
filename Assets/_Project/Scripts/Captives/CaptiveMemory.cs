using System.Collections.Generic;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>
    /// Which cages the player has broken open in this run: they stay open and empty when their
    /// region comes back. Forgotten at the start of every run; not in the save file.
    /// </summary>
    public static class CaptiveMemory
    {
        private static readonly HashSet<long> s_opened = new HashSet<long>();

        public static int OpenedCount => s_opened.Count;

        public static bool IsOpened(long id)
        {
            return s_opened.Contains(id);
        }

        /// <summary>True the first time a cage is opened.</summary>
        public static bool MarkOpened(long id)
        {
            return s_opened.Add(id);
        }

        public static void Reset()
        {
            s_opened.Clear();
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_opened.Clear();
        }
    }
}
