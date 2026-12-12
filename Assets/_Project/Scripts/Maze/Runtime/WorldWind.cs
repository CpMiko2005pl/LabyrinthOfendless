using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The wind of the world: where it blows, how hard, and where the gusts are. The foliage
    /// shader reads it as the globals <c>_LabyrinthWind</c> and <c>_LabyrinthWindPhase</c>
    /// (Shaders/Include/LabyrinthWind.hlsl); sound and gameplay read it here.
    /// <see cref="WorldWindDriver"/> advances it every frame; the weather may set
    /// <see cref="Strength"/>, <see cref="Gustiness"/> and <see cref="Direction"/> at any time.
    /// </summary>
    public static class WorldWind
    {
        /// <summary>A light, restless breeze.</summary>
        public const float DefaultStrength = 0.45f;

        public const float DefaultGustiness = 0.75f;

        /// <summary>xyz: unit direction the wind blows toward, w: strength 0..1.</summary>
        public const string WindPropertyName = "_LabyrinthWind";

        /// <summary>x: metres the gusts have travelled, y: sway clock, z: flutter clock, w: gustiness.</summary>
        public const string PhasePropertyName = "_LabyrinthWindPhase";

        private static readonly int s_windId = Shader.PropertyToID(WindPropertyName);
        private static readonly int s_phaseId = Shader.PropertyToID(PhasePropertyName);

        // The fog banks drift this way too (FogModel.Wind in Scripts/Environment).
        private static readonly Vector3 s_defaultDirection = new Vector3(0.9f, 0f, 0.4f).normalized;

        private static Vector3 s_direction = s_defaultDirection;
        private static float s_strength = DefaultStrength;
        private static float s_gustiness = DefaultGustiness;
        private static double s_gustTravel;
        private static double s_swayClock;
        private static double s_flutterClock;

        /// <summary>Strength of the wind without the gusts, 0 (still) .. 1 (storm).</summary>
        public static float Strength
        {
            get => s_strength;
            set => s_strength = Mathf.Clamp01(value);
        }

        /// <summary>0 blows evenly; 1 swings between lulls and gusts of 1.75 times the strength.</summary>
        public static float Gustiness
        {
            get => s_gustiness;
            set => s_gustiness = Mathf.Clamp01(value);
        }

        /// <summary>Unit vector the wind blows toward; always level.</summary>
        public static Vector3 Direction
        {
            get => s_direction;
            set
            {
                value.y = 0f;
                s_direction = value.sqrMagnitude > 0.0001f ? value.normalized : s_defaultDirection;
            }
        }

        /// <summary>Speed at which the gust fronts travel downwind, in metres per second.</summary>
        public static float GustSpeed => Mathf.Lerp(3f, 9f, s_strength);

        /// <summary>
        /// Where the gusts are at a world position right now: 0 (lull) .. 1 (gust). The same
        /// field the foliage shader computes (LabyrinthWindGust).
        /// </summary>
        public static float SampleGust(Vector3 worldPosition)
        {
            // The gusts stay where they are when the origin of the world shifts.
            worldPosition += WorldOrigin.PatternOffset;
            float along = worldPosition.x * s_direction.x + worldPosition.z * s_direction.z - (float)s_gustTravel;
            float across = worldPosition.z * s_direction.x - worldPosition.x * s_direction.z;
            float broad = Mathf.Sin(along * 0.11f + Mathf.Sin(across * 0.07f) * 1.3f);
            float fine = Mathf.Sin(along * 0.29f + across * 0.17f + 1.7f);
            float gust = Mathf.Clamp01(0.5f + 0.34f * broad + 0.22f * fine);
            return gust * gust * (3f - 2f * gust);
        }

        /// <summary>
        /// How hard the wind pushes at a world position right now, gusts included: what the
        /// plants there feel and what the wind should sound like. 0 .. about 1.75.
        /// </summary>
        public static float SampleStrength(Vector3 worldPosition)
        {
            return s_strength * Mathf.Lerp(1f, 0.25f + 1.5f * SampleGust(worldPosition), s_gustiness);
        }

        /// <summary>Moves the gusts and the clocks on and hands the wind to the shaders.</summary>
        public static void Advance(float deltaTime)
        {
            s_gustTravel += GustSpeed * deltaTime;
            s_swayClock += Mathf.Lerp(0.6f, 1.4f, s_strength) * deltaTime;
            s_flutterClock += Mathf.Lerp(0.7f, 1.3f, s_strength) * deltaTime;
            Apply();
        }

        /// <summary>Puts strength, gustiness and direction back to the defaults.</summary>
        public static void ResetToDefault()
        {
            s_direction = s_defaultDirection;
            s_strength = DefaultStrength;
            s_gustiness = DefaultGustiness;
            Apply();
        }

        private static void Apply()
        {
            Shader.SetGlobalVector(s_windId, new Vector4(s_direction.x, 0f, s_direction.z, s_strength));
            Shader.SetGlobalVector(s_phaseId, new Vector4((float)s_gustTravel, (float)s_swayClock, (float)s_flutterClock, s_gustiness));
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_gustTravel = 0d;
            s_swayClock = 0d;
            s_flutterClock = 0d;
            ResetToDefault();
        }
    }
}
