using System;
using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.UI
{
    public static class DailyMaze
    {
        // Use the UTC calendar everywhere, including when a run crosses midnight.
        public static int Seed(DateTimeOffset instant)
        {
            var date = instant.UtcDateTime;
            return date.Year * 10000 + date.Month * 100 + date.Day;
        }

        private static string Key(int seed) => "DailyMaze.Best." + seed;

        public static int Best(int seed) => PlayerPrefs.GetInt(Key(seed), 0);

        public static void Record(float depth)
        {
            if (RunMode.DailySeed is not int seed) return;
            int metres = DepthRecord.WholeMetres(depth);
            if (metres > Best(seed)) PlayerPrefs.SetInt(Key(seed), metres);
        }
    }
}
