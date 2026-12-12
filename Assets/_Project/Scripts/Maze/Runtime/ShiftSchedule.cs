using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// When the labyrinth rebuilds itself (the Shift, DESIGN 3.7): every 12 to 25 minutes of play,
    /// never in the first 10 minutes of a run. The gaps come from the world seed, so a world
    /// shifts on the same clock every time it is played. Pure functions.
    /// </summary>
    public static class ShiftSchedule
    {
        /// <summary>No Shift before this much of the run has been played, seconds.</summary>
        public const float EarliestSeconds = 600f;

        /// <summary>Shortest gap between two Shifts, seconds.</summary>
        public const float MinIntervalSeconds = 720f;

        /// <summary>Longest gap between two Shifts, seconds.</summary>
        public const float MaxIntervalSeconds = 1500f;

        /// <summary>How long the stone grinds and the ground shakes before the walls move, seconds.</summary>
        public const float WarningSeconds = 20f;

        /// <summary>After a chase or an episode of the One ends, the labyrinth keeps still this long more, seconds.</summary>
        public const float CalmSeconds = 15f;

        private const int IntervalSalt = 0x53484654;

        /// <summary>The gap before Shift number <paramref name="index"/> (0 for the first), seconds.</summary>
        public static float Interval(int worldSeed, int index)
        {
            float t = MazeHash.Value01(worldSeed, index, IntervalSalt);
            return Mathf.Lerp(MinIntervalSeconds, MaxIntervalSeconds, t);
        }

        /// <summary>Seconds of play after which the first Shift of a run falls due.</summary>
        public static float FirstAt(int worldSeed)
        {
            return Mathf.Max(EarliestSeconds, Interval(worldSeed, 0));
        }

        /// <summary>
        /// How hard the ground shakes, 0 to 1, a given time into the warning: three swells that
        /// grow stronger, the last one at the moment the walls move, then quiet. Read by the
        /// camera (<see cref="Core.WorldTremor"/>) and the dust from the walls.
        /// </summary>
        public static float Tremor(float secondsIntoWarning)
        {
            float t = secondsIntoWarning;
            if (t <= 0f || t >= WarningSeconds + 3f)
            {
                return 0f;
            }

            float strength = Swell(t, 3.5f, 2.2f) * 0.35f;
            strength = Mathf.Max(strength, Swell(t, 10f, 2.6f) * 0.6f);
            strength = Mathf.Max(strength, Swell(t, WarningSeconds - 1f, 3.2f));
            // A low murmur underneath from the first second to the end.
            float murmur = Mathf.Clamp01(t / 2f) * Mathf.Clamp01((WarningSeconds + 3f - t) / 3f) * 0.12f;
            return Mathf.Clamp01(Mathf.Max(strength, murmur));
        }

        private static float Swell(float t, float peak, float halfWidth)
        {
            float x = Mathf.Abs(t - peak) / halfWidth;
            return x >= 1f ? 0f : 1f - x * x * (3f - 2f * x);
        }
    }
}
