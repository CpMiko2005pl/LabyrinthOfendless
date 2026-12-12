using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>Selected before the world starts, retained until the run ends.</summary>
    public static class RunMode
    {
        public static int? DailySeed { get; private set; }
        public static bool IsDaily => DailySeed.HasValue;
        public static bool IsWalk { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            DailySeed = null;
            IsWalk = false;
        }

        public static void StartDaily(int seed)
        {
            Reset();
            DailySeed = seed;
        }

        public static void StartWalk()
        {
            Reset();
            IsWalk = true;
        }
    }
}
