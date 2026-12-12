using LabyrinthOfEndless.Core;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// How much more or less often each kind of weather follows in a land: one multiplier per
    /// <see cref="Atmosphere.WeatherPreset"/>, applied to the columns of the table of
    /// <see cref="WeatherModel.Next(Atmosphere.WeatherPreset, float, in WeatherBias)"/>.
    /// A request (<see cref="Atmosphere.RequestWeather"/>) ignores it.
    /// </summary>
    public readonly struct WeatherBias
    {
        public WeatherBias(float overcast, float clearing, float fog, float drizzle, float rain, float storm)
        {
            Overcast = overcast;
            Clearing = clearing;
            Fog = fog;
            Drizzle = drizzle;
            Rain = rain;
            Storm = storm;
        }

        /// <summary>Every weather as often as the table says.</summary>
        public static WeatherBias None => new WeatherBias(1f, 1f, 1f, 1f, 1f, 1f);

        public float Overcast { get; }

        public float Clearing { get; }

        public float Fog { get; }

        public float Drizzle { get; }

        public float Rain { get; }

        public float Storm { get; }

        /// <summary>The multiplier of a weather; 1 for a default-constructed bias.</summary>
        public float Of(Atmosphere.WeatherPreset preset)
        {
            float value;
            switch (preset)
            {
                case Atmosphere.WeatherPreset.Clearing: value = Clearing; break;
                case Atmosphere.WeatherPreset.Fog: value = Fog; break;
                case Atmosphere.WeatherPreset.Drizzle: value = Drizzle; break;
                case Atmosphere.WeatherPreset.Rain: value = Rain; break;
                case Atmosphere.WeatherPreset.Storm: value = Storm; break;
                default: value = Overcast; break;
            }

            // default(WeatherBias) has zeros: treat it as no bias at all.
            return IsDefault ? 1f : value;
        }

        private bool IsDefault => Overcast == 0f && Clearing == 0f && Fog == 0f && Drizzle == 0f && Rain == 0f && Storm == 0f;
    }
}
