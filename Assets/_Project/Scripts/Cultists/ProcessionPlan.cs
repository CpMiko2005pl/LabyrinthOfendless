using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// The procession of a region, if it has one: how many walk, along which stretch of the main
    /// route (from the first chamber it crosses to the last) and where they stop for a ritual.
    /// A pure function of the region, so it is the same on every visit; <see cref="Id"/> does not
    /// change when the Shift rebuilds the region, so the dead stay dead.
    /// </summary>
    public sealed class ProcessionPlan
    {
        private const int Salt = 0x43554C54; // "CULT"

        /// <summary>Routes shorter than this many nodes are not walked.</summary>
        public const int MinRouteNodes = 8;

        private readonly Vector2Int[] _route;
        private readonly int[] _stops;

        private ProcessionPlan(long id, Vector2Int region, int version, int size, bool walksByDay, float start, Vector2Int[] route, int[] stops)
        {
            Id = id;
            Region = region;
            Version = version;
            Size = size;
            WalksByDay = walksByDay;
            Start = start;
            _route = route;
            _stops = stops;
        }

        /// <summary>Stable for the world seed and region; the low byte numbers the members (<see cref="MemberId"/>).</summary>
        public long Id { get; }

        public Vector2Int Region { get; }

        /// <summary>The region version (Shift) the route was planned on.</summary>
        public int Version { get; }

        public int Size { get; }

        /// <summary>True for the few that walk by day as well as by night.</summary>
        public bool WalksByDay { get; }

        /// <summary>Where along the route (0 to 1) the procession prefers to appear.</summary>
        public float Start { get; }

        /// <summary>Nodes of the main route the procession walks, in order.</summary>
        public IReadOnlyList<Vector2Int> Route => _route;

        /// <summary>Indices into <see cref="Route"/> where a ritual is held: the first and the last always.</summary>
        public IReadOnlyList<int> Stops => _stops;

        /// <summary>The identity of one member of the procession, for remembering the dead.</summary>
        public static long MemberId(long processionId, int member) => processionId | (long)(member + 1);

        public static long IdOf(int worldSeed, Vector2Int region)
        {
            unchecked
            {
                long regionPart = MazeHash.Hash(worldSeed, region.x, region.y, Salt);
                return (regionPart << 32) | 0x43550000L;
            }
        }

        /// <summary>The plan of <paramref name="region"/>, or null when no procession walks there.</summary>
        public static ProcessionPlan For(RegionData region)
        {
            if (region == null || region.IsHome)
            {
                return null;
            }

            int depth = region.Coordinates.y;
            long id = WorldLayout.VersionedId(IdOf(region.WorldSeed, region.Coordinates), region.Version);
            int seed = MazeHash.Combine(region.WorldSeed, Salt);
            Vector2Int c = region.Coordinates;
            if (MazeHash.Value01(seed, c.x, c.y, 1) >= CultistRules.RegionChance(depth))
            {
                return null;
            }

            if (!TryRoute(region, out Vector2Int[] route, out int[] stops))
            {
                return null;
            }

            int size = CultistRules.GroupSize(depth, MazeHash.Value01(seed, c.x, c.y, 2));
            bool byDay = MazeHash.Value01(seed, c.x, c.y, 3) < CultistRules.DayWalkerShare;
            float start = MazeHash.Value01(seed, c.x, c.y, 4);
            return new ProcessionPlan(id, c, region.Version, size, byDay, start, route, stops);
        }

        /// <summary>
        /// A procession of <paramref name="size"/> for any region, whatever its depth and luck: for
        /// tests and look checks only (the game uses <see cref="For"/>). Null if the route is too short.
        /// </summary>
        public static ProcessionPlan Forced(RegionData region, int size)
        {
            if (region == null || !TryRoute(region, out Vector2Int[] route, out int[] stops))
            {
                return null;
            }

            size = Mathf.Clamp(size, CultistRules.MinGroup, CultistRules.MaxGroup);
            return new ProcessionPlan(IdOf(region.WorldSeed, region.Coordinates) ^ 0x7F000000L, region.Coordinates,
                region.Version, size, true, 0.5f, route, stops);
        }

        // The main route from the first chamber it passes to the last, with a stop in the middle
        // of each chamber; with fewer than two chambers, a stretch of it with stops at both ends.
        private static bool TryRoute(RegionData region, out Vector2Int[] route, out int[] stops)
        {
            IReadOnlyList<Vector2Int> main = region.MainRoute;
            route = null;
            stops = null;
            if (main == null || main.Count < MinRouteNodes)
            {
                return false;
            }

            var found = new List<int>();
            int runStart = -1;
            int runChamber = -1;
            for (int i = 0; i <= main.Count; i++)
            {
                int chamber = i < main.Count ? region.GetChamberIndex(main[i].x, main[i].y) : -1;
                if (chamber == runChamber)
                {
                    continue;
                }

                if (runChamber >= 0)
                {
                    found.Add((runStart + i - 1) / 2);
                }

                runChamber = chamber;
                runStart = i;
            }

            int first;
            int last;
            if (found.Count >= 2)
            {
                first = found[0];
                last = found[found.Count - 1];
            }
            else
            {
                first = main.Count / 6;
                last = main.Count - 1 - main.Count / 6;
                found.Clear();
                found.Add(first);
                found.Add(last);
            }

            if (last - first + 1 < MinRouteNodes)
            {
                return false;
            }

            route = new Vector2Int[last - first + 1];
            for (int i = 0; i < route.Length; i++)
            {
                route[i] = main[first + i];
            }

            stops = new int[found.Count];
            for (int i = 0; i < found.Count; i++)
            {
                stops[i] = found[i] - first;
            }

            return true;
        }
    }
}
