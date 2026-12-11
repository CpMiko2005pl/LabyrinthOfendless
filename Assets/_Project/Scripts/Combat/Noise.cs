using System;
using UnityEngine;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>
    /// Where sounds that matter to the game are announced: shots, blows, running. Listeners
    /// (enemies, later the tension director) decide for themselves whether they heard it.
    /// </summary>
    public static class Noise
    {
        public static event Action<NoiseEvent> Emitted;

        public static void Emit(Vector3 position, float radius, GameObject source)
        {
            if (radius > 0f)
            {
                Emitted?.Invoke(new NoiseEvent(position, radius, source));
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Emitted = null;
        }
    }
}
