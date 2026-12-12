using UnityEngine;
using UnityEngine.Rendering;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Ambient light taken from the sky: the large-scale brightness of the sky shader is
    /// evaluated in a few dozen directions and gathered into the spherical harmonics that
    /// Unity lights every surface with. The side of a wall that faces the brighter half of
    /// the sky is therefore lighter, and nothing is rendered or read back to get there.
    /// </summary>
    public static class SkyAmbient
    {
        private const int DirectionCount = 48;

        // Mean of the thin and thick cloud brightness in LabyrinthSky.hlsl (CloudParams z and w).
        // Close together: a heavy, even deck whose thinner parts are only a little lighter.
        public const float ThinCloud = 1.0f;
        public const float ThickCloud = 0.68f;
        private const float MeanCloud = (ThinCloud + ThickCloud) * 0.5f;
        // Mean of how much glow thin and thick cloud let through (LabyrinthSky.hlsl, `through`).
        private const float MeanThrough = (0.85f + 0.55f) * 0.5f;
        private const float NightBoost = 1.4f;

        /// <summary>
        /// How much of the sky's brightness reaches the stone. Below 1: the walls are wet and
        /// dark under a heavy sky, and stand against it rather than glow with it.
        /// </summary>
        public const float Strength = 0.8f;

        /// <summary>
        /// How far the ambient light is pulled from the colour of the sky toward white. The
        /// sky and the fog are blue-grey; the stone and the moss keep their own colour.
        /// </summary>
        public const float Neutrality = 0.7f;

        private static readonly Vector3[] s_directions = FibonacciSphere(DirectionCount);

        /// <summary>The ambient probe for a state of the sky.</summary>
        public static SphericalHarmonicsL2 Compute(in AtmosphereState state)
        {
            var probe = new SphericalHarmonicsL2();
            // With this weight, lights of colour c from every direction add up to an ambient
            // of exactly c. AddDirectionalLight(d, c, 1) evaluates to 2c facing the light and
            // averages 8c/17 over the sphere (measured; the tests pin it down).
            float weight = 17f / (8f * DirectionCount);
            // At night a little more than the sky gives: an eye used to the dark still makes
            // out the stone, and the image must not sink into plain black.
            float boost = Strength * (1f + NightBoost * state.Darkness);
            for (int i = 0; i < s_directions.Length; i++)
            {
                Vector3 direction = s_directions[i];
                probe.AddDirectionalLight(direction, Neutral(Radiance(direction, state)), weight * boost);
            }

            return probe;
        }

        /// <summary>
        /// Brightness of the sky in a direction, without the detail of the clouds: the same
        /// gradient, sun side and glows as LabyrinthSkyColor in LabyrinthSky.hlsl.
        /// </summary>
        public static Color Radiance(Vector3 direction, in AtmosphereState state)
        {
            if (direction.y < 0f)
            {
                // Looking down between the walls: wet stone lit by the same sky.
                return Color.Lerp(state.FogColor, state.SkyGround, Mathf.Clamp01(-direction.y * 5f));
            }

            Color deck = Color.Lerp(state.SkyHorizon, state.SkyZenith, Mathf.Sqrt(direction.y)) * MeanCloud;

            float sunAmount = Vector3.Dot(direction, state.SunDirection);
            deck *= 1f + state.SunSide * sunAmount;

            float sunFacing = Mathf.Max(0f, sunAmount);
            float sunGlow = Mathf.Pow(sunFacing, 8f) * 0.6f + Mathf.Pow(sunFacing, 48f) * 0.4f;
            float moonFacing = Mathf.Max(0f, Vector3.Dot(direction, state.MoonDirection));
            float moonGlow = Mathf.Pow(moonFacing, 24f) * 0.5f + Mathf.Pow(moonFacing, 220f) * 1.2f;

            // What an average cloud lets through (LabyrinthSky.hlsl, `through`).
            Color color = deck + state.SunGlow * (sunGlow * MeanThrough) + state.MoonGlow * (moonGlow * MeanThrough);
            color.a = 1f;
            return color;
        }

        /// <summary>A colour pulled toward a grey of the same brightness by <see cref="Neutrality"/>.</summary>
        public static Color Neutral(Color color)
        {
            float luminance = 0.2126f * color.r + 0.7152f * color.g + 0.0722f * color.b;
            Color result = Color.Lerp(color, new Color(luminance, luminance, luminance), Neutrality);
            result.a = 1f;
            return result;
        }

        private static Vector3[] FibonacciSphere(int count)
        {
            var directions = new Vector3[count];
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < count; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / count;
                float radius = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                float angle = golden * i;
                directions[i] = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
            }

            return directions;
        }
    }
}
