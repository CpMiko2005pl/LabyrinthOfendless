using System.Collections.Generic;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>
    /// Which cages the player has broken open in this run: they stay open and empty when their
    /// region comes back. Written to the save file (version 9) at a hideout checkpoint, so
    /// "Kontynuuj" keeps them broken; a new run forgets them. The save is read before the player
    /// exists, and <see cref="CaptiveField"/> starts a run when the player spawns, so a continued
    /// run hands its cages over with <see cref="PrepareContinue"/> and <see cref="BeginRun"/>
    /// applies them instead of wiping the set.
    /// </summary>
    public static class CaptiveMemory
    {
        private static readonly HashSet<long> s_opened = new HashSet<long>();
        private static List<long> s_pendingContinue;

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

        /// <summary>Copies the opened cages (in id order, so saves compare equal) into <paramref name="into"/>.</summary>
        public static void CopyTo(List<long> into)
        {
            into.Clear();
            into.AddRange(s_opened);
            into.Sort();
        }

        /// <summary>
        /// A continued run's opened cages, read from the save before the player exists. Applied
        /// once by <see cref="BeginRun"/> when the run starts.
        /// </summary>
        public static void PrepareContinue(IReadOnlyList<long> opened)
        {
            s_pendingContinue = opened == null ? null : new List<long>(opened);
        }

        /// <summary>Starts a run: a continued run takes the save's opened cages, a new run forgets them.</summary>
        public static void BeginRun()
        {
            s_opened.Clear();
            if (s_pendingContinue != null)
            {
                for (int i = 0; i < s_pendingContinue.Count; i++)
                {
                    s_opened.Add(s_pendingContinue[i]);
                }

                s_pendingContinue = null;
            }
        }

        public static void Reset()
        {
            s_opened.Clear();
            s_pendingContinue = null;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_opened.Clear();
            s_pendingContinue = null;
        }
    }
}
