using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;

namespace LabyrinthOfEndless.Footprints
{
    /// <summary>How the debug override bends <see cref="AshGround"/>; see there.</summary>
    public enum AshDebugOverride
    {
        /// <summary>The world as it is: ash only where the provider says.</summary>
        AsWorld = 0,

        /// <summary>Ash under every step, in any land. For showing and testing the mechanic today.</summary>
        Everywhere = 1,

        /// <summary>No ash anywhere, whatever the provider says.</summary>
        Nowhere = 2,
    }

    /// <summary>
    /// Where ash lies, asked through one static door. The answer comes from
    /// <see cref="Provider"/> (the <see cref="DefaultAshGround"/> unless someone puts their
    /// own <see cref="IAshGround"/> there), unless <see cref="DebugOverride"/> bends it for
    /// a demonstration. The override is a plain in-memory switch: it starts at
    /// <see cref="AshDebugOverride.AsWorld"/> on every Play and is never saved. The Editor
    /// menu Tools/Labyrinth/Footprints flips it; code may set it directly.
    /// </summary>
    public static class AshGround
    {
        private static IAshGround s_provider = DefaultAshGround.Instance;

        /// <summary>The ground truth about ash. Setting null restores the default.</summary>
        public static IAshGround Provider
        {
            get => s_provider;
            set => s_provider = value ?? DefaultAshGround.Instance;
        }

        /// <summary>Bends every answer for a demonstration; see the class remarks.</summary>
        public static AshDebugOverride DebugOverride { get; set; } = AshDebugOverride.AsWorld;

        /// <summary>True when the floor at a scene position would take a footprint now.</summary>
        public static bool IsAshAt(Vector3 worldPosition)
        {
            switch (DebugOverride)
            {
                case AshDebugOverride.Everywhere: return true;
                case AshDebugOverride.Nowhere: return false;
                default: return s_provider.IsAshAt(worldPosition);
            }
        }

        /// <summary>True when a whole land is ash-covered, the override included.</summary>
        public static bool IsAshLand(LandKind land)
        {
            switch (DebugOverride)
            {
                case AshDebugOverride.Everywhere: return true;
                case AshDebugOverride.Nowhere: return false;
                default: return s_provider.IsAshLand(land);
            }
        }

        /// <summary>
        /// The region a scene position stands in, from the streamer's grid. False while no
        /// world runs. Shared with the footprint system, which tags every print with its
        /// region so the Shift can take the prints of rebuilt regions away.
        /// </summary>
        public static bool TryRegionAt(Vector3 worldPosition, out Vector2Int region)
        {
            region = default;
            MazeWorld world = MazeWorld.Instance;
            if (world == null || world.Streamer == null)
            {
                return false;
            }

            StreamingPlanner.Grid grid = world.Streamer.Grid;
            if (grid.PitchX <= 0f || grid.PitchZ <= 0f)
            {
                return false;
            }

            Vector2Int origin = world.OriginRegion;
            region = new Vector2Int(
                origin.x + Mathf.FloorToInt(worldPosition.x / grid.PitchX),
                origin.y + Mathf.FloorToInt(worldPosition.z / grid.PitchZ));
            return true;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_provider = DefaultAshGround.Instance;
            DebugOverride = AshDebugOverride.AsWorld;
        }
    }

    /// <summary>
    /// The ash of the design: everywhere in the land Popielisko, nowhere else. Popielisko
    /// is not in <see cref="LandKind"/> yet (the generator has four lands, none of them
    /// ash), so today no land answers true and the mechanic sleeps unless the debug
    /// override wakes it. When the land arrives, <see cref="IsAshLand"/> is the one line
    /// to teach it. A position is ash when the land of its own region is — read from
    /// <see cref="LandMap"/>, so a walker one region past a gate is judged by the ground
    /// under their feet, not by the player's region.
    /// </summary>
    public sealed class DefaultAshGround : IAshGround
    {
        public static readonly DefaultAshGround Instance = new DefaultAshGround();

        private DefaultAshGround()
        {
        }

        public bool IsAshAt(Vector3 worldPosition)
        {
            IWorld world = WorldEvents.Current;
            if (world == null)
            {
                return false;
            }

            if (!AshGround.TryRegionAt(worldPosition, out Vector2Int region))
            {
                return IsAshLand(world.Land);
            }

            return IsAshLand(LandMap.Of(world.Seed, region));
        }

        public bool IsAshLand(LandKind land)
        {
            // Popielisko (DESIGN 3.5, from about 2.5 km) has no LandKind value yet: no
            // land that exists today is ash. Teach the new value here when it lands.
            return false;
        }
    }
}
