using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// How hard the ground shakes right now, 0 to 1: while the labyrinth rebuilds itself (the
    /// Shift, <see cref="WorldEvents.ShiftComing"/>) the world publishes it every frame. The
    /// camera shakes with it (<see cref="CameraOffset"/>); sound and effects may read it too.
    /// </summary>
    public static class WorldTremor
    {
        private const float MaxSway = 0.014f;
        private const float MaxBounce = 0.02f;
        private const float MaxRoll = 0.6f;

        /// <summary>0 when the ground is still, 1 at the strongest.</summary>
        public static float Strength { get; private set; }

        /// <summary>Called by the world every frame while something shakes the ground, and with 0 when it stops.</summary>
        public static void Publish(float strength)
        {
            Strength = Mathf.Clamp01(strength);
        }

        /// <summary>
        /// The shake of a first-person camera at the current <see cref="Strength"/>: a small
        /// local offset (metres) and roll (degrees), smooth noise rather than random jumps.
        /// Zero when the ground is still. Allocates nothing.
        /// </summary>
        public static Vector3 CameraOffset(float time, out float rollDegrees)
        {
            float strength = Strength;
            if (strength <= 0f)
            {
                rollDegrees = 0f;
                return Vector3.zero;
            }

            float sway = Mathf.PerlinNoise(time * 11f, 0.31f) * 2f - 1f;
            float bounce = Mathf.PerlinNoise(0.73f, time * 14f) * 2f - 1f;
            float roll = Mathf.PerlinNoise(time * 9f, 5.17f) * 2f - 1f;
            rollDegrees = roll * MaxRoll * strength;
            return new Vector3(sway * MaxSway, bounce * MaxBounce, 0f) * strength;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Strength = 0f;
        }
    }
}
