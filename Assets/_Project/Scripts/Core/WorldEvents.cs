using System;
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
        }
    }
}
