using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>How each style of fire burns: its light, its embers and its sound.</summary>
    public readonly struct FireProfile
    {
        public FireProfile(float intensity, float range, Vector3 lightOffset, float flutter, float embersPerSecond, float emberRadius,
            float soundRange, float soundVolume)
        {
            Intensity = intensity;
            Range = range;
            LightOffset = lightOffset;
            Flutter = flutter;
            EmbersPerSecond = embersPerSecond;
            EmberRadius = emberRadius;
            SoundRange = soundRange;
            SoundVolume = soundVolume;
        }

        /// <summary>Mean intensity of the point light.</summary>
        public float Intensity { get; }

        public float Range { get; }

        /// <summary>Where the light hangs over the flame, in the frame of the fire.</summary>
        public Vector3 LightOffset { get; }

        /// <summary>How much the light flickers, 0 (steady) to 1 (an open fire).</summary>
        public float Flutter { get; }

        /// <summary>Zero for a fire without embers.</summary>
        public float EmbersPerSecond { get; }

        public float EmberRadius { get; }

        /// <summary>Zero for a fire without a crackle.</summary>
        public float SoundRange { get; }

        public float SoundVolume { get; }

        public bool HasEmbers => EmbersPerSecond > 0f;

        public bool HasSound => SoundRange > 0f;

        public static FireProfile Get(FireStyle style)
        {
            switch (style)
            {
                case FireStyle.Brazier: return new FireProfile(7.5f, 9.5f, new Vector3(0f, 0.45f, 0f), 0.9f, 9f, 0.14f, 20f, 0.7f);
                case FireStyle.Torch: return new FireProfile(3.6f, 7.5f, new Vector3(0f, 0.22f, 0.12f), 0.75f, 3f, 0.035f, 9f, 0.28f);
                case FireStyle.Lamp: return new FireProfile(1.6f, 4.5f, new Vector3(0f, 0.04f, 0f), 0.25f, 0f, 0f, 0f, 0f);
                default: return new FireProfile(10f, 11f, new Vector3(0f, 0.7f, 0f), 1f, 14f, 0.22f, 25f, 0.9f);
            }
        }
    }
}
