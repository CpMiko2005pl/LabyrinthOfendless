using System;
using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// The meeting point between the world generator and everything that lives in the world.
    /// The generator calls <see cref="RaiseReady"/>; the player, enemies and HUD call
    /// <see cref="Subscribe"/> and create themselves in the callback.
    /// </summary>
    public static class WorldEvents
    {
        private static Action<IWorld> s_ready;
        private static Action s_unloaded;
        private static Action<RegionChange> s_regionChanged;
        private static Action s_areaChanged;
        private static Action<Vector3> s_originShifted;
        private static Action<LandKind, LandKind> s_landChanged;
        private static Action<float> s_shiftComing;
        private static Action<IReadOnlyList<Vector2Int>> s_shifted;

        /// <summary>The world that is ready right now, or null while none is.</summary>
        public static IWorld Current { get; private set; }

        /// <summary>
        /// Calls <paramref name="onReady"/> for the current world, if one is ready, and again
        /// every time a new world becomes ready (for example after a restart). The order in
        /// which systems start therefore does not matter.
        /// </summary>
        public static void Subscribe(Action<IWorld> onReady)
        {
            if (onReady == null)
            {
                return;
            }

            s_ready += onReady;
            if (Current != null)
            {
                onReady(Current);
            }
        }

        public static void Unsubscribe(Action<IWorld> onReady)
        {
            s_ready -= onReady;
        }

        /// <summary>Raised when the current world is about to be torn down.</summary>
        public static event Action Unloaded
        {
            add => s_unloaded += value;
            remove => s_unloaded -= value;
        }

        /// <summary>
        /// Raised when the player has walked through a gate into another region. The world's
        /// <see cref="IWorld.PlayerRegion"/> and <see cref="IWorld.RegionDepth"/> already
        /// show the new region.
        /// </summary>
        public static event Action<RegionChange> RegionChanged
        {
            add => s_regionChanged += value;
            remove => s_regionChanged -= value;
        }

        /// <summary>
        /// Raised when the loaded part of the world has changed and its NavMesh has caught up:
        /// <see cref="IWorld.EnemySpawnPoints"/>, <see cref="IWorld.EnemySpots"/> and
        /// <see cref="IWorld.LootSpots"/> were refilled. Places that were listed before and are
        /// not any more have been released; anything still standing there is out of the world.
        /// </summary>
        public static event Action AreaChanged
        {
            add => s_areaChanged += value;
            remove => s_areaChanged -= value;
        }

        /// <summary>
        /// Raised when the world has been re-centred to keep coordinates small. Everything in
        /// the world, static or not, has just moved by the offset given, within one frame;
        /// whoever keeps an object or a remembered position in world space must add the offset
        /// to it in the handler. The world's own geometry, NavMesh, spawn position and lists
        /// are already moved when the event is raised.
        /// </summary>
        public static event Action<Vector3> OriginShifted
        {
            add => s_originShifted += value;
            remove => s_originShifted -= value;
        }

        /// <summary>
        /// Raised when the player has walked through a gate into a region of another land
        /// (previous land, land now), right after <see cref="RegionChanged"/>. The world's
        /// <see cref="IWorld.Land"/> already shows the new land. Not raised when a world
        /// becomes ready: read <see cref="IWorld.Land"/> in the ready callback.
        /// </summary>
        public static event Action<LandKind, LandKind> LandChanged
        {
            add => s_landChanged += value;
            remove => s_landChanged -= value;
        }

        /// <summary>
        /// Raised when the labyrinth begins to rebuild itself (the Shift, DESIGN 3.7): stone
        /// grinds in the distance, the ground shakes (<see cref="WorldTremor"/>) and dust runs
        /// down the walls. The argument is the number of seconds until the walls move
        /// (<see cref="Shifted"/>); a chase or an episode of the One can hold them a little longer.
        /// </summary>
        public static event Action<float> ShiftComing
        {
            add => s_shiftComing += value;
            remove => s_shiftComing -= value;
        }

        /// <summary>
        /// Raised when the labyrinth has rebuilt itself, with the coordinates of the regions
        /// that changed (sorted by row, then column; possibly none). Those regions lie at least two
        /// regions from the player's, none of them is built or wanted, and the region of the
        /// hideout of the last save is never among them; the next time one is loaded it has a new
        /// layout, new places (new <see cref="WorldSpot.Id"/>s) and new hideouts, behind the same
        /// gates. The list belongs to the world: copy what you keep.
        /// </summary>
        public static event Action<IReadOnlyList<Vector2Int>> Shifted
        {
            add => s_shifted += value;
            remove => s_shifted -= value;
        }

        /// <summary>Called by the world when the warning of a Shift begins.</summary>
        public static void RaiseShiftComing(float seconds)
        {
            s_shiftComing?.Invoke(seconds);
        }

        /// <summary>
        /// Called by the world when it has rebuilt the given regions. Every listener is called
        /// even if one before it throws: a fault in one system (the chalk, say) must not leave
        /// traps, barriers or the rumble on the old layout.
        /// </summary>
        public static void RaiseShifted(IReadOnlyList<Vector2Int> regions)
        {
            Action<IReadOnlyList<Vector2Int>> listeners = s_shifted;
            if (listeners == null)
            {
                return;
            }

            foreach (Delegate listener in listeners.GetInvocationList())
            {
                try
                {
                    ((Action<IReadOnlyList<Vector2Int>>)listener)(regions);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        /// <summary>Called by the world when the player's region belongs to another land than the one before.</summary>
        public static void RaiseLandChanged(LandKind previous, LandKind now)
        {
            s_landChanged?.Invoke(previous, now);
        }

        /// <summary>Called by the world when the player's region has changed.</summary>
        public static void RaiseRegionChanged(RegionChange change)
        {
            s_regionChanged?.Invoke(change);
        }

        /// <summary>Called by the world after its lists of places were refilled.</summary>
        public static void RaiseAreaChanged()
        {
            s_areaChanged?.Invoke();
        }

        /// <summary>Called by the world after it has moved itself by <paramref name="offset"/>.</summary>
        public static void RaiseOriginShifted(Vector3 offset)
        {
            s_originShifted?.Invoke(offset);
        }

        /// <summary>
        /// Called by the generator once geometry, colliders and the NavMesh exist.
        /// </summary>
        public static void RaiseReady(IWorld world)
        {
            if (world == null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            Current = world;
            s_ready?.Invoke(world);
        }

        /// <summary>Called by the generator before it destroys the current world.</summary>
        public static void RaiseUnloaded()
        {
            if (Current == null)
            {
                return;
            }

            s_unloaded?.Invoke();
            Current = null;
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Current = null;
            s_ready = null;
            s_unloaded = null;
            s_regionChanged = null;
            s_areaChanged = null;
            s_originShifted = null;
            s_landChanged = null;
            s_shiftComing = null;
            s_shifted = null;
        }
    }
}
