using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>Shared by weather and world beds, which live in separate assemblies.</summary>
    public static class AmbienceMix
    {
        public static float MusicGain { get; private set; } = 1f;
        public static float Gain => MusicGain * AnomalyPresence.AmbienceGain;

        public static void SetChaseIntensity(float intensity)
        {
            MusicGain = GainForChase(intensity);
        }

        public static float GainForChase(float intensity) =>
            Mathf.Pow(10f, -4f * Mathf.Clamp01(intensity) / 20f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => MusicGain = 1f;
    }
}
