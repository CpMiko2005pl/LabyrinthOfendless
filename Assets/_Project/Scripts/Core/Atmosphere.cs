using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// The meeting point between the sky, fog and time of day (Scripts/Environment) and
    /// gameplay. The environment writes the current state here every frame; gameplay reads it
    /// (for example to shorten the sight range of enemies in fog and at night) and may ask
    /// for another time of day or fog through the Request methods. While no environment
    /// runs, the values describe a clear day.
    /// </summary>
    public static class Atmosphere
    {
        /// <summary>Named moments of the day.</summary>
        public enum TimePreset
        {
            Dawn,
            Day,
            Dusk,
            Night
        }

        /// <summary>How much fog the weather aims for. The fog still drifts around the preset.</summary>
        public enum FogPreset
        {
            Thin,
            Normal,
            Thick
        }

        /// <summary>Visibility reported while no environment runs, in metres.</summary>
        public const float ClearVisibilityRange = 400f;

        private const float ClearDayTime = 0.5f;

        private static float? s_timeRequest;
        private static FogPreset? s_fogRequest;
        private static bool? s_clockRequest;

        /// <summary>
        /// Time of day, 0..1: 0 is midnight, 0.5 noon. The sun is up between about 0.17 and
        /// 0.83, so the night takes a third of the cycle.
        /// </summary>
        public static float TimeOfDay { get; private set; } = ClearDayTime;

        /// <summary>How dark it is: 0 by day, about 0.3 at dawn and dusk, 1 in deep night.</summary>
        public static float Darkness { get; private set; }

        /// <summary>
        /// How far a person at eye height can be made out through the fog, in metres. Darkness
        /// is not included: combine it with <see cref="Darkness"/> where the light matters.
        /// </summary>
        public static float VisibilityRange { get; private set; } = ClearVisibilityRange;

        /// <summary>True while the clock stands still.</summary>
        public static bool ClockPaused { get; private set; }

        /// <summary>The time of day (0..1) a preset stands for.</summary>
        public static float TimeOf(TimePreset preset)
        {
            switch (preset)
            {
                case TimePreset.Dawn: return 0.2f;
                case TimePreset.Day: return 0.5f;
                case TimePreset.Dusk: return 0.8f;
                default: return 0f;
            }
        }

        /// <summary>Asks the environment to jump to a time of day, 0..1.</summary>
        public static void RequestTime(float timeOfDay)
        {
            s_timeRequest = Mathf.Repeat(timeOfDay, 1f);
        }

        /// <summary>Asks the environment to jump to a named moment of the day.</summary>
        public static void RequestTime(TimePreset preset)
        {
            RequestTime(TimeOf(preset));
        }

        /// <summary>Asks the environment to move the fog toward a preset over a few seconds.</summary>
        public static void RequestFog(FogPreset preset)
        {
            s_fogRequest = preset;
        }

        /// <summary>Asks the environment to stop or restart the clock.</summary>
        public static void RequestClockPaused(bool paused)
        {
            s_clockRequest = paused;
        }

        /// <summary>Called by the environment once per frame with the state it has just applied.</summary>
        public static void Publish(float timeOfDay, float darkness, float visibilityRange, bool clockPaused)
        {
            TimeOfDay = Mathf.Repeat(timeOfDay, 1f);
            Darkness = Mathf.Clamp01(darkness);
            VisibilityRange = Mathf.Max(0f, visibilityRange);
            ClockPaused = clockPaused;
        }

        /// <summary>For the environment: takes a pending time request, if there is one.</summary>
        public static bool TryTakeTimeRequest(out float timeOfDay)
        {
            timeOfDay = s_timeRequest ?? 0f;
            bool pending = s_timeRequest.HasValue;
            s_timeRequest = null;
            return pending;
        }

        /// <summary>For the environment: takes a pending fog request, if there is one.</summary>
        public static bool TryTakeFogRequest(out FogPreset preset)
        {
            preset = s_fogRequest ?? FogPreset.Normal;
            bool pending = s_fogRequest.HasValue;
            s_fogRequest = null;
            return pending;
        }

        /// <summary>For the environment: takes a pending clock request, if there is one.</summary>
        public static bool TryTakeClockRequest(out bool paused)
        {
            paused = s_clockRequest ?? false;
            bool pending = s_clockRequest.HasValue;
            s_clockRequest = null;
            return pending;
        }

        /// <summary>Puts everything back to a clear day with no pending requests.</summary>
        public static void Reset()
        {
            TimeOfDay = ClearDayTime;
            Darkness = 0f;
            VisibilityRange = ClearVisibilityRange;
            ClockPaused = false;
            s_timeRequest = null;
            s_fogRequest = null;
            s_clockRequest = null;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Reset();
        }
    }
}
