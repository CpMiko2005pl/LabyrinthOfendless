using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// What "Kontynuuj" hands the vignettes from the save: the ammunition already taken and the
    /// attempt in the ledger of the gates (<see cref="GateLedger"/>) the run belongs to. Kept until
    /// the player of the continued run appears; a new run takes nothing and starts afresh.
    /// </summary>
    public static class VignetteContinue
    {
        private static readonly List<long> s_taken = new List<long>();
        private static long s_attempt;
        private static bool s_pending;

        /// <summary>The run about to start continues a save holding these.</summary>
        public static void Prepare(IReadOnlyList<long> taken, long attempt)
        {
            s_taken.Clear();
            if (taken != null)
            {
                s_taken.AddRange(taken);
            }

            s_attempt = attempt;
            s_pending = true;
        }

        /// <summary>
        /// The player of a run appeared: fills <paramref name="taken"/> with what the continued save
        /// had taken (or clears it for a new run) and gives the attempt to resume, 0 for a new one.
        /// Once: the next run starts afresh.
        /// </summary>
        public static long TakeFor(HashSet<long> taken)
        {
            taken.Clear();
            if (!s_pending)
            {
                return 0;
            }

            for (int i = 0; i < s_taken.Count; i++)
            {
                taken.Add(s_taken[i]);
            }

            long attempt = s_attempt;
            Forget();
            return attempt;
        }

        public static void Forget()
        {
            s_taken.Clear();
            s_attempt = 0;
            s_pending = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Forget();
        }
    }
}
