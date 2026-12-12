using System;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>Raised at the physical threshold, never when merely approaching the room.</summary>
    public static class AnomalyPresence
    {
        public static event Action<bool> Changed;
        public static bool Inside { get; private set; }
        public static float Strength { get; private set; }
        public static float AmbienceGain => Mathf.Lerp(1f, 0.12f, Strength);

        public static void Step(bool inside, float seconds)
        {
            bool crossed = Inside != inside;
            Inside = inside;
            Strength = Mathf.MoveTowards(Strength, inside ? 1f : 0f, seconds * (inside ? 1.5f : 0.7f));
            if (crossed) Changed?.Invoke(inside);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Changed = null;
            Inside = false;
            Strength = 0f;
        }
    }
}
