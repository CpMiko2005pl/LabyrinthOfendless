using LabyrinthOfEndless.Core;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Environment.Editor
{
    /// <summary>
    /// Tools/Labyrinth/Environment: jump to a time of day, change the fog and stop the clock
    /// while the game runs. Made for looking around and for taking screenshots. Everything
    /// goes through <see cref="Atmosphere"/>, the same requests gameplay may make.
    /// </summary>
    public static class EnvironmentMenu
    {
        public const string Root = "Tools/Labyrinth/Environment/";
        public const string DawnItem = Root + "Dawn";
        public const string DayItem = Root + "Day";
        public const string DuskItem = Root + "Dusk";
        public const string NightItem = Root + "Night";
        public const string ThinFogItem = Root + "Thin Fog";
        public const string NormalFogItem = Root + "Normal Fog";
        public const string ThickFogItem = Root + "Thick Fog";
        public const string PauseItem = Root + "Pause Clock";
        public const string ResumeItem = Root + "Resume Clock";
        public const string LogItem = Root + "Log State";

        [MenuItem(DawnItem, priority = 100)]
        public static void Dawn() => Atmosphere.RequestTime(Atmosphere.TimePreset.Dawn);

        [MenuItem(DayItem, priority = 101)]
        public static void Day() => Atmosphere.RequestTime(Atmosphere.TimePreset.Day);

        [MenuItem(DuskItem, priority = 102)]
        public static void Dusk() => Atmosphere.RequestTime(Atmosphere.TimePreset.Dusk);

        [MenuItem(NightItem, priority = 103)]
        public static void Night() => Atmosphere.RequestTime(Atmosphere.TimePreset.Night);

        [MenuItem(ThinFogItem, priority = 120)]
        public static void ThinFog() => Atmosphere.RequestFog(Atmosphere.FogPreset.Thin);

        [MenuItem(NormalFogItem, priority = 121)]
        public static void NormalFog() => Atmosphere.RequestFog(Atmosphere.FogPreset.Normal);

        [MenuItem(ThickFogItem, priority = 122)]
        public static void ThickFog() => Atmosphere.RequestFog(Atmosphere.FogPreset.Thick);

        [MenuItem(PauseItem, priority = 140)]
        public static void PauseClock() => Atmosphere.RequestClockPaused(true);

        [MenuItem(ResumeItem, priority = 141)]
        public static void ResumeClock() => Atmosphere.RequestClockPaused(false);

        [MenuItem(LogItem, priority = 160)]
        public static void LogState() => Debug.Log("[Environment] " + AtmosphereSystem.Instance.Describe());

        [MenuItem(DawnItem, true)]
        [MenuItem(DayItem, true)]
        [MenuItem(DuskItem, true)]
        [MenuItem(NightItem, true)]
        [MenuItem(ThinFogItem, true)]
        [MenuItem(NormalFogItem, true)]
        [MenuItem(ThickFogItem, true)]
        [MenuItem(LogItem, true)]
        private static bool IsRunning() => Application.isPlaying && AtmosphereSystem.IsRunning;

        [MenuItem(PauseItem, true)]
        private static bool CanPause() => IsRunning() && !Atmosphere.ClockPaused;

        [MenuItem(ResumeItem, true)]
        private static bool CanResume() => IsRunning() && Atmosphere.ClockPaused;
    }
}
