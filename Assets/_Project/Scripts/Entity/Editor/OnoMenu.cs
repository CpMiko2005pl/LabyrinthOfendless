using LabyrinthOfEndless.Core;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Entity.Editor
{
    /// <summary>Play Mode tools for Ono: start or end an episode at once, make night or dawn, log the state.</summary>
    public static class OnoMenu
    {
        private const string Root = "Tools/Labyrinth/Ono/";

        [MenuItem(Root + "Start Episode Now", false, 10)]
        public static void StartNow()
        {
            OnoDirector director = OnoDirector.Instance;
            if (director != null)
            {
                director.ForceBegin(4f);
                Debug.Log("[Ono] " + director.Describe());
            }
        }

        [MenuItem(Root + "Start Episode With Announcement", false, 11)]
        public static void StartFull()
        {
            OnoDirector director = OnoDirector.Instance;
            if (director != null)
            {
                director.ForceBegin();
                Debug.Log("[Ono] " + director.Describe());
            }
        }

        [MenuItem(Root + "End Episode", false, 12)]
        public static void End()
        {
            OnoDirector director = OnoDirector.Instance;
            if (director != null)
            {
                director.ForceEnd();
                Debug.Log("[Ono] " + director.Describe());
            }
        }

        [MenuItem(Root + "Make Night", false, 30)]
        public static void Night() => Atmosphere.RequestTime(Atmosphere.TimePreset.Night);

        [MenuItem(Root + "Make Dawn", false, 31)]
        public static void Dawn() => Atmosphere.RequestTime(Atmosphere.TimePreset.Dawn);

        [MenuItem(Root + "Log State", false, 50)]
        public static void Log()
        {
            OnoDirector director = OnoDirector.Instance;
            Debug.Log(director != null ? "[Ono] " + director.Describe() + " dreadValue=" + Dread.Value.ToString("0.00") : "[Ono] No director (not in Play, or no world).");
        }

        [MenuItem(Root + "Start Episode Now", true)]
        [MenuItem(Root + "Start Episode With Announcement", true)]
        [MenuItem(Root + "End Episode", true)]
        [MenuItem(Root + "Make Night", true)]
        [MenuItem(Root + "Make Dawn", true)]
        private static bool InPlay() => Application.isPlaying;
    }
}
