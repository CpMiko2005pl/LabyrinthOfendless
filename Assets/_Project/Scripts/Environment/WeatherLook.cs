using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// What one kind of weather does to the world. The weather blends these numbers linearly
    /// from one preset to the next, so every value in between is a valid weather too.
    /// </summary>
    public struct WeatherLook
    {
        /// <summary>How hard it rains, 0..1.</summary>
        public float Rain;

        /// <summary>How stormy it is, 0..1: lightning comes more often the higher it is.</summary>
        public float Storm;

        /// <summary>Multiplier of the fog density on top of the time of day.</summary>
        public float Fog;

        /// <summary>
        /// The cloud deck: 0 is the usual heavy overcast, 1 a storm sky so low and thick that
        /// the day goes dim, -1 a thinning deck with gaps and a brighter sun behind it.
        /// </summary>
        public float Heaviness;

        /// <summary>Strength of the wind, as <c>WorldWind.Strength</c> takes it.</summary>
        public float Wind;

        /// <summary>Gustiness of the wind, as <c>WorldWind.Gustiness</c> takes it.</summary>
        public float Gustiness;

        /// <summary>The wetness the world dries toward while it does not rain.</summary>
        public float DryWetness;

        public static WeatherLook Lerp(in WeatherLook a, in WeatherLook b, float t)
        {
            t = Mathf.Clamp01(t);
            return new WeatherLook
            {
                Rain = Mathf.Lerp(a.Rain, b.Rain, t),
                Storm = Mathf.Lerp(a.Storm, b.Storm, t),
                Fog = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(a.Fog, 0.01f)), Mathf.Log(Mathf.Max(b.Fog, 0.01f)), t)),
                Heaviness = Mathf.Lerp(a.Heaviness, b.Heaviness, t),
                Wind = Mathf.Lerp(a.Wind, b.Wind, t),
                Gustiness = Mathf.Lerp(a.Gustiness, b.Gustiness, t),
                DryWetness = Mathf.Lerp(a.DryWetness, b.DryWetness, t),
            };
        }
    }
}
