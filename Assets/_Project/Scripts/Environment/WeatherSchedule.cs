using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// Which weather it is and where it is heading. A weather holds for a few minutes, then
    /// the schedule picks the next one (<see cref="WeatherModel.Next"/>) and blends into it
    /// over about a minute. A request starts the blend at once, from whatever the sky looks
    /// like at that moment, and the requested weather then holds its full time.
    /// </summary>
    public sealed class WeatherSchedule
    {
        private WeatherRandom _random;
        private WeatherLook _from;
        private WeatherLook _to;
        private float _blend = 1f;
        private float _blendSeconds = 1f;
        private float _holdLeft;

        /// <param name="seed">The same seed gives the same sequence of weathers.</param>
        /// <param name="start">The weather at the start; it holds for a shortened time.</param>
        public WeatherSchedule(uint seed, Atmosphere.WeatherPreset start)
        {
            _random = new WeatherRandom(seed);
            Target = start;
            _from = _to = WeatherModel.LookOf(start);
            Look = _to;
            // The first change comes a little sooner, so a run does not open with one long weather.
            _holdLeft = WeatherModel.HoldSeconds(start, _random.NextFloat()) * 0.6f;
        }

        /// <summary>
        /// Which weather tends to follow in the land the player is in (<see cref="LandAtmosphere.Weather"/>).
        /// It steers the next change the schedule picks; requests ignore it.
        /// </summary>
        public WeatherBias Bias { get; set; } = WeatherBias.None;

        /// <summary>The weather the sky is in, or moving toward while <see cref="IsChanging"/>.</summary>
        public Atmosphere.WeatherPreset Target { get; private set; }

        /// <summary>The blended look right now.</summary>
        public WeatherLook Look { get; private set; }

        /// <summary>True while one weather is blending into the next.</summary>
        public bool IsChanging => _blend < 1f;

        /// <summary>Progress of the current change, 0..1 (1 once it has arrived).</summary>
        public float Blend => _blend;

        /// <summary>Seconds left before the next weather starts to move in (0 while changing).</summary>
        public float HoldLeft => _holdLeft;

        /// <summary>Moves the weather on by <paramref name="deltaTime"/> seconds.</summary>
        public void Advance(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (_blend < 1f)
            {
                _blend = Mathf.Min(1f, _blend + deltaTime / _blendSeconds);
                // Smooth at both ends, so the rain swells and fades instead of switching.
                float t = _blend * _blend * (3f - 2f * _blend);
                Look = WeatherLook.Lerp(_from, _to, t);
                return;
            }

            _holdLeft -= deltaTime;
            if (_holdLeft <= 0f)
            {
                MoveTo(WeatherModel.Next(Target, _random.NextFloat(), Bias));
            }
        }

        /// <summary>Starts the change to <paramref name="preset"/> now. Asking for the weather it already is only renews its time.</summary>
        public void Request(Atmosphere.WeatherPreset preset)
        {
            if (preset == Target)
            {
                _holdLeft = Mathf.Max(_holdLeft, WeatherModel.HoldSeconds(preset, _random.NextFloat()));
                return;
            }

            MoveTo(preset);
        }

        /// <summary>Ends a change at once: the weather is its target from now on. For tools and screenshots.</summary>
        public void FinishChange()
        {
            if (_blend >= 1f)
            {
                return;
            }

            _blend = 1f;
            Look = _to;
        }

        private void MoveTo(Atmosphere.WeatherPreset next)
        {
            _blendSeconds = WeatherModel.BlendSeconds(Target, next);
            _from = Look;
            _to = WeatherModel.LookOf(next);
            Target = next;
            _blend = 0f;
            _holdLeft = WeatherModel.HoldSeconds(next, _random.NextFloat());
        }
    }
}
