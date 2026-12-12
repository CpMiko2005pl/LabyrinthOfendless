using System;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    public static class EnemyEvents
    {
        public static event Action<int, Vector3> HunterSpotted;
        public static event Action<int, Vector3> HunterCalledAlly;

        public static void ReportHunterSpotted(int hunterId, Vector3 position)
        {
            HunterSpotted?.Invoke(hunterId, position);
        }

        public static void ReportHunterCalled(int pairId, Vector3 position)
        {
            HunterCalledAlly?.Invoke(pairId, position);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            HunterSpotted = null;
            HunterCalledAlly = null;
        }
    }
}
