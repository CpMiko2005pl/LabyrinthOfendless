using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEditor;
using UnityEngine;

namespace LabyrinthOfEndless.Editor
{
    /// <summary>
    /// Tools/Labyrinth/Lands: forces the land of the region the player wakes in, so a land can
    /// be looked at without walking there, and logs the land the player is in. The forced land
    /// is remembered for the editor session only (it is off again after a restart) and handed
    /// to <see cref="LandMap.HomeOverride"/> after every domain reload, including the one that
    /// starts Play Mode. It takes effect when the world is generated, so set it before Play.
    /// </summary>
    [InitializeOnLoad]
    public static class LandMenu
    {
        private const string Root = "Tools/Labyrinth/Lands/";
        private const string KindKey = "LabyrinthOfEndless.Lands.HomeOverride";
        private const string OffItem = Root + "Start Region: As Generated";
        private const string OvergrownItem = Root + "Start Region: Overgrown Walls";
        private const string MarshItem = Root + "Start Region: Misty Marshes";
        private const string QuarterItem = Root + "Start Region: Hunter Quarter";
        private const string ForestItem = Root + "Start Region: Dead Forest";
        private const string AshItem = Root + "Start Region: Popielisko";
        private const string PaleItem = Root + "Start Region: Blade Mury";
        private const string DeepItem = Root + "Start Region: Glebia";

        static LandMenu()
        {
            LandMap.HomeOverride = HomeOverride;
        }

        /// <summary>The land forced on the start region in this editor session, or null.</summary>
        public static LandKind? HomeOverride
        {
            get
            {
                int value = SessionState.GetInt(KindKey, -1);
                return value >= 0 && value < LandMap.Count ? (LandKind)value : (LandKind?)null;
            }

            set
            {
                SessionState.SetInt(KindKey, value.HasValue ? (int)value.Value : -1);
                LandMap.HomeOverride = value;
                Debug.Log("[Lands] Start region: " + (value.HasValue ? value.Value + " (forced)" : "as generated")
                    + (Application.isPlaying ? ". Takes effect in the next Play session." : "."));
            }
        }

        [MenuItem(OffItem, priority = 60)]
        private static void ForceOff() => HomeOverride = null;

        [MenuItem(OvergrownItem, priority = 61)]
        private static void ForceOvergrown() => HomeOverride = LandKind.OvergrownWalls;

        [MenuItem(MarshItem, priority = 62)]
        private static void ForceMarsh() => HomeOverride = LandKind.MistyMarshes;

        [MenuItem(ForestItem, priority = 63)]
        private static void ForceForest() => HomeOverride = LandKind.DeadForest;

        [MenuItem(QuarterItem, priority = 64)]
        private static void ForceQuarter() => HomeOverride = LandKind.HunterQuarter;

        [MenuItem(AshItem, priority = 65)]
        private static void ForceAsh() => HomeOverride = LandKind.Popielisko;

        [MenuItem(PaleItem, priority = 66)]
        private static void ForcePale() => HomeOverride = LandKind.BladeMury;

        [MenuItem(DeepItem, priority = 67)]
        private static void ForceDeep() => HomeOverride = LandKind.Glebia;

        [MenuItem(DeepItem, true)]
        private static bool CheckDeep() => Check(DeepItem, HomeOverride == LandKind.Glebia);

        [MenuItem(PaleItem, true)]
        private static bool CheckPale() => Check(PaleItem, HomeOverride == LandKind.BladeMury);

        [MenuItem(AshItem, true)]
        private static bool CheckAsh() => Check(AshItem, HomeOverride == LandKind.Popielisko);

        [MenuItem(QuarterItem, true)]
        private static bool CheckQuarter() => Check(QuarterItem, HomeOverride == LandKind.HunterQuarter);

        [MenuItem(OffItem, true)]
        private static bool CheckOff() => Check(OffItem, !HomeOverride.HasValue);

        [MenuItem(OvergrownItem, true)]
        private static bool CheckOvergrown() => Check(OvergrownItem, HomeOverride == LandKind.OvergrownWalls);

        [MenuItem(MarshItem, true)]
        private static bool CheckMarsh() => Check(MarshItem, HomeOverride == LandKind.MistyMarshes);

        [MenuItem(ForestItem, true)]
        private static bool CheckForest() => Check(ForestItem, HomeOverride == LandKind.DeadForest);

        /// <summary>Logs the land of the player's region and of the regions around it.</summary>
        [MenuItem(Root + "Log Current Land", priority = 80)]
        public static void LogCurrentLand()
        {
            MazeWorld world = MazeWorld.Instance;
            if (world == null || !world.IsReady)
            {
                Debug.Log("[Lands] No world is running. Start region forced: " + (HomeOverride.HasValue ? HomeOverride.Value.ToString() : "no") + ".");
                return;
            }

            Vector2Int region = world.PlayerRegion;
            var line = new System.Text.StringBuilder();
            line.Append("[Lands] Region ").Append(region.x).Append(',').Append(region.y).Append(": ")
                .Append(world.Land).Append(" (").Append(LandMap.DisplayName(world.Land)).Append("). Onward:");
            for (int dx = -1; dx <= 1; dx++)
            {
                Vector2Int ahead = new Vector2Int(region.x + dx, region.y + 1);
                line.Append(' ').Append(ahead.x).Append(',').Append(ahead.y).Append('=').Append(LandMap.Of(world.Seed, ahead));
            }

            Debug.Log(line.ToString());
        }

        private static bool Check(string item, bool on)
        {
            Menu.SetChecked(item, on);
            return true;
        }
    }
}
