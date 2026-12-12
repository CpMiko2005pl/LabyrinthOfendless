using UnityEngine;

namespace LabyrinthOfEndless.Items
{
    /// <summary>
    /// The numbers of a road flare (DESIGN 4.3): it burns 40 s with a hard red light that fills
    /// a chamber, sputters as it burns and dies in its last seconds. Its light keeps the Lost
    /// away and its glow over the walls brings hunters from far off.
    /// </summary>
    public static class FlareModel
    {
        /// <summary>How long a flare burns, seconds.</summary>
        public const float BurnSeconds = 40f;

        /// <summary>The last seconds in which it gutters out.</summary>
        public const float DyingSeconds = 4f;

        /// <summary>Reach of its light, metres; a camp fire reaches 11.</summary>
        public const float LightRange = 24f;

        /// <summary>Intensity of its light at full burn; a camp fire has 10.</summary>
        public const float LightIntensity = 32f;

        /// <summary>The Lost will not stay this close to a burning flare, metres.</summary>
        public const float LostKeepAway = 14f;

        /// <summary>Hunters this far off see the glow and come to look, metres.</summary>
        public const float HunterSight = 170f;

        /// <summary>Striking it hisses; this is how far that is heard, metres.</summary>
        public const float IgniteNoise = 9f;

        /// <summary>Colour of the light: the red of strontium, a little toward pink.</summary>
        public static readonly Color LightColor = new Color(1f, 0.20f, 0.11f);

        /// <summary>
        /// How strongly the flare burns <paramref name="age"/> seconds after it was struck, 0..1:
        /// it flares up in the first half second, sputters while it burns and gutters at the end.
        /// <paramref name="flicker"/> is a slow noise 0..1 for the sputter.
        /// </summary>
        public static float Strength(float age, float flicker)
        {
            if (age < 0f || age >= BurnSeconds)
            {
                return 0f;
            }

            float start = Mathf.SmoothStep(0f, 1f, age / 0.5f);
            float end = Mathf.Clamp01((BurnSeconds - age) / DyingSeconds);
            // Near its end the flame catches and drops: the sputter grows as it dies.
            float sputter = Mathf.Lerp(0.12f, 0.45f, 1f - end);
            return start * end * (1f - sputter + sputter * Mathf.Clamp01(flicker));
        }

        /// <summary>A point <paramref name="distance"/> metres from the flare, on the far side of <paramref name="from"/>.</summary>
        public static Vector3 AwayFrom(Vector3 flare, Vector3 from, float distance)
        {
            Vector3 away = from - flare;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f)
            {
                away = Vector3.forward;
            }

            return flare + away.normalized * distance;
        }
    }
}
