using UnityEngine;

namespace LabyrinthOfEndless.Cultists
{
    /// <summary>
    /// The numbers of the Cultists (DESIGN.md 5): where and when processions walk, how they walk,
    /// what makes them break formation and what being taken alive costs. Pure functions, so the
    /// rules can be tested without a scene.
    /// </summary>
    public static class CultistRules
    {
        /// <summary>
        /// Regions this many gates toward the Beacon (region row) and deeper may hold a procession.
        /// The home region and the first row (the Marshes) never do: by the Dead Forest the player
        /// has met the Lost and the Hunters and has a few rounds.
        /// </summary>
        public const int MinDepth = 2;

        public const int MinGroup = 3;
        public const int MaxGroup = 5;

        /// <summary>Processions in the loaded area at once, at most.</summary>
        public const int MaxProcessions = 2;

        /// <summary>Share of processions that also walk by day; the rest walk from dusk to dawn.</summary>
        public const float DayWalkerShare = 0.15f;

        /// <summary><c>Atmosphere.Darkness</c> from which the night processions walk (dusk).</summary>
        public const float DuskDarkness = 0.3f;

        /// <summary>Gap between two Cultists walking in single file, metres.</summary>
        public const float Spacing = 2.4f;

        /// <summary>Walking pace of a procession, m/s: slow and steady, well below the player's walk.</summary>
        public const float Pace = 0.95f;

        /// <summary>A procession never appears closer to the player than this, metres.</summary>
        public const float MinSpawnDistance = 60f;

        /// <summary>A procession farther than this from the player is taken away when out of sight, metres.</summary>
        public const float DespawnDistance = 230f;

        /// <summary>The torch of the one who leads lights the ground this far; walking into it is noticed, metres.</summary>
        public const float LeaderLightReach = 7f;

        /// <summary>The torches of the others (no light of their own, only the flame) are noticed this close, metres.</summary>
        public const float TorchLightReach = 4.5f;

        /// <summary>Standing on the route this close in front of the leader blocks it, metres.</summary>
        public const float BlockReach = 1.8f;

        /// <summary>Noises fainter than this (radius, metres) are ignored while walking: steps, a stone.</summary>
        public const float LoudNoise = 30f;

        /// <summary>A loud noise (a shot) breaks formation only this close to one of them, metres.</summary>
        public const float ShotReach = 20f;

        /// <summary>A hostile of another faction is turned on this close, metres; during a ritual only at <see cref="RitualTouch"/>.</summary>
        public const float HostileReach = 12f;

        /// <summary>A ritual is not interrupted: only a hit or someone this close breaks it, metres.</summary>
        public const float RitualTouch = 3.5f;

        public const float MinRitualSeconds = 22f;
        public const float MaxRitualSeconds = 34f;

        /// <summary>A Cultist who reaches the player this close (with a clear view) takes them, metres.</summary>
        public const float CaptureReach = 1.8f;

        /// <summary>Once taken, the player cannot be taken again for this long, seconds.</summary>
        public const float CaptureCooldown = 300f;

        /// <summary>A Cultist breaks off a chase and walks back after this long, seconds.</summary>
        public const float MaxChaseSeconds = 50f;

        /// <summary>Chance that a region at <paramref name="depth"/> (region row) has a procession.</summary>
        public static float RegionChance(int depth)
        {
            if (depth < MinDepth)
            {
                return 0f;
            }

            return depth == MinDepth ? 0.5f : depth == MinDepth + 1 ? 0.6f : 0.7f;
        }

        /// <summary>How far behind its place the leader may lag before the way counts as blocked, metres.</summary>
        public const float BlockedOffset = 2.5f;

        /// <summary>Slower than this the leader counts as standing still, metres per second.</summary>
        public const float BlockedSpeed = 0.2f;

        /// <summary>
        /// True when the leader cannot walk its place on the route: no complete path, standing
        /// still off its place, or a complete path that loops far around to reach a place a few
        /// metres away (a shut gate on a loop edge: the way round exists, so the path is complete
        /// and moving, but it is not the route). Seen in Play 2026-12-12: with only the first two
        /// cases the file detoured round a closed gate instead of turning back.
        /// </summary>
        public static bool RouteBlocked(float offSlotMetres, bool pathComplete, float speedMetresPerSecond, float pathRemainingMetres)
        {
            if (offSlotMetres <= BlockedOffset)
            {
                return false;
            }

            if (!pathComplete || speedMetresPerSecond < BlockedSpeed)
            {
                return true;
            }

            return pathRemainingMetres > offSlotMetres * 1.8f + 4f;
        }

        /// <summary>Size of a procession from a roll in [0, 1): 3 or 4 near the edge of their land, up to 5 deeper.</summary>
        public static int GroupSize(int depth, float roll)
        {
            int span = depth >= MinDepth + 2 ? 3 : 2;
            return Mathf.Clamp(MinGroup + Mathf.Min(span - 1, (int)(Mathf.Clamp01(roll) * span)), MinGroup, MaxGroup);
        }

        /// <summary>How many break formation against one threat: two, three from a group of five.</summary>
        public static int ChasersFor(int groupSize)
        {
            return groupSize >= 5 ? 3 : 2;
        }

        /// <summary>How far the chant of a walking procession carries, metres.</summary>
        public const float ChantReachWalking = 26f;

        /// <summary>How far the chant of a ritual carries, metres.</summary>
        public const float ChantReachRitual = 38f;

        /// <summary>
        /// How far the chant carries: farther in a ritual, and up to 60 % farther when the
        /// player's head is not clear (<c>Core.Sanity</c> below the sway threshold).
        /// </summary>
        public static float ChantReach(bool ritual, float sanity)
        {
            float reach = ritual ? ChantReachRitual : ChantReachWalking;
            return reach * (1f + 0.6f * LabyrinthOfEndless.Core.Sanity.Below(sanity, LabyrinthOfEndless.Core.Sanity.SwayBelow));
        }

        /// <summary>True while a procession walks: from dusk to dawn, or always for the few that walk by day.</summary>
        public static bool Walks(float darkness, bool walksByDay)
        {
            return walksByDay || darkness >= DuskDarkness;
        }

        /// <summary>True when a Cultist who reached the player may take them now.</summary>
        public static bool CanCapture(float now, float lastCapture, bool onoEpisode, bool walkMode, bool playerAlive)
        {
            return playerAlive && !onoEpisode && !walkMode && now - lastCapture >= CaptureCooldown;
        }

        /// <summary>
        /// The price of being taken: half of all rounds, rounded down, taken from the loose rounds
        /// first so the pistol stays loaded if it can. The flashlight battery is emptied.
        /// </summary>
        public static void AmmoAfterCapture(int loaded, int reserve, out int keptLoaded, out int keptReserve)
        {
            loaded = Mathf.Max(0, loaded);
            reserve = Mathf.Max(0, reserve);
            int taken = (loaded + reserve) / 2;
            int fromReserve = Mathf.Min(reserve, taken);
            keptReserve = reserve - fromReserve;
            keptLoaded = loaded - (taken - fromReserve);
        }
    }
}
