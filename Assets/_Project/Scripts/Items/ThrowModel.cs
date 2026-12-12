using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    /// <summary>
    /// The numbers of throwing (DESIGN 14.1): how hard a stone or a flare leaves the hand and how
    /// far its landing is heard. A stone that strikes stone at full speed is heard about as far as
    /// running feet; a bounce or a roll much less.
    /// </summary>
    public static class ThrowModel
    {
        /// <summary>Speed of a thrown stone as it leaves the hand, m/s: about 14 m when aimed level, past 20 m when aimed up.</summary>
        public const float StoneSpeed = 15f;

        /// <summary>A flare is lobbed, not hurled: it should land burning a few metres ahead.</summary>
        public const float FlareSpeed = 8.5f;

        /// <summary>How far a stone striking stone at full speed is heard, metres.</summary>
        public const float LoudestStone = 24f;

        /// <summary>Impacts slower than this are not heard by anyone, m/s.</summary>
        public const float QuietestImpact = 2f;

        /// <summary>Impacts below this radius are left out of the noise, metres.</summary>
        public const float SmallestNoise = 5f;

        /// <summary>
        /// The velocity of a throw along <paramref name="aim"/> (the view direction): a little
        /// lifted, so a level aim carries, plus what the thrower's own running gives it.
        /// </summary>
        public static Vector3 LaunchVelocity(Vector3 aim, float speed, Vector3 throwerVelocity)
        {
            aim = aim.sqrMagnitude > 1e-6f ? aim.normalized : Vector3.forward;
            // The arm lifts a level throw by about 10 degrees, less when already aimed up.
            float lift = Mathf.Lerp(0.18f, 0.02f, Mathf.Clamp01(aim.y * 2f));
            Vector3 direction = (aim + Vector3.up * lift).normalized;
            Vector3 carried = new Vector3(throwerVelocity.x, 0f, throwerVelocity.z) * 0.6f;
            return direction * speed + carried;
        }

        /// <summary>
        /// How far an impact at <paramref name="speed"/> m/s is heard, metres; 0 when it is too
        /// soft to matter. Grows with the square root of the energy.
        /// </summary>
        public static float ImpactNoiseRadius(float speed)
        {
            if (speed < QuietestImpact)
            {
                return 0f;
            }

            float radius = LoudestStone * Mathf.Clamp01(speed / StoneSpeed);
            return radius < SmallestNoise ? 0f : radius;
        }

        /// <summary>Loudness of the impact sound, 0..1, for an impact at <paramref name="speed"/> m/s.</summary>
        public static float ImpactVolume(float speed)
        {
            return Mathf.Clamp01(Mathf.InverseLerp(0.6f, StoneSpeed * 0.8f, speed));
        }
    }
}
