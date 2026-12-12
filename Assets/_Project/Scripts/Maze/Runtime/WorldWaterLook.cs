using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The shader globals every water surface reads (Labyrinth/Water): the ripple, rain and
    /// floating-debris textures, shared by the standing water of the lands and the cisterns,
    /// and the rain on the water, eased every frame from <see cref="Atmosphere.Rain"/>.
    /// Nothing here allocates after <see cref="Publish"/>.
    /// </summary>
    public static class WorldWaterLook
    {
        /// <summary>Frames per second of the rain ring atlas (30 frames make one loop).</summary>
        public const float RainRingFramesPerSecond = 24f;

        /// <summary>Seconds the rain on the water takes to follow the weather most of the way.</summary>
        public const float RainEaseSeconds = 4f;

        private static readonly int s_ripplesA = Shader.PropertyToID("_LabyrinthWaterRipplesA");
        private static readonly int s_ripplesB = Shader.PropertyToID("_LabyrinthWaterRipplesB");
        private static readonly int s_rain = Shader.PropertyToID("_LabyrinthWaterRain");
        private static readonly int s_duckweed = Shader.PropertyToID("_LabyrinthWaterDuckweed");
        private static readonly int s_leaves = Shader.PropertyToID("_LabyrinthWaterLeaves");
        private static readonly int s_state = Shader.PropertyToID("_LabyrinthWaterState");

        private static float s_bound;
        private static float s_clock;

        /// <summary>Rain on the water now, 0..1 (follows <see cref="Atmosphere.Rain"/> with a delay).</summary>
        public static float Rain { get; private set; }

        /// <summary>True when the textures were found and handed to the shaders.</summary>
        public static bool HasTextures => s_bound > 0f;

        /// <summary>Hands the water textures of the settings to the shaders; without them the water stays plain.</summary>
        public static void Publish(MazeVisualSettings settings)
        {
            bool complete = settings != null && settings.WaterRipplesA != null && settings.WaterRipplesB != null
                && settings.WaterRainRings != null && settings.WaterDuckweed != null && settings.WaterLeaves != null;
            s_bound = complete ? 1f : 0f;
            if (complete)
            {
                Shader.SetGlobalTexture(s_ripplesA, settings.WaterRipplesA);
                Shader.SetGlobalTexture(s_ripplesB, settings.WaterRipplesB);
                Shader.SetGlobalTexture(s_rain, settings.WaterRainRings);
                Shader.SetGlobalTexture(s_duckweed, settings.WaterDuckweed);
                Shader.SetGlobalTexture(s_leaves, settings.WaterLeaves);
            }

            Rain = Atmosphere.Rain;
            Apply();
        }

        /// <summary>Moves the rain rings on and eases the rain toward the weather. Call once per frame.</summary>
        public static void Advance(float deltaTime)
        {
            deltaTime = Mathf.Max(0f, deltaTime);
            Rain = Mathf.Lerp(Rain, Atmosphere.Rain, 1f - Mathf.Exp(-deltaTime * 3f / RainEaseSeconds));
            // The atlas loops every 30 frames, so the clock wraps there and never loses precision.
            s_clock = Mathf.Repeat(s_clock + deltaTime * RainRingFramesPerSecond, 30f);
            Apply();
        }

        /// <summary>Turns the textures off again (the world is gone).</summary>
        public static void Clear()
        {
            s_bound = 0f;
            Rain = 0f;
            Apply();
        }

        private static void Apply()
        {
            Shader.SetGlobalVector(s_state, new Vector4(Rain, s_clock, s_bound, 0f));
        }
    }
}
