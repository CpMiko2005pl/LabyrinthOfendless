using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Sanity
{
    /// <summary>Puts the sanity director into every labyrinth that becomes ready; the scene takes it away again.</summary>
    public static class SanityBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
        }

        private static void OnWorldReady(IWorld world)
        {
            if (!RunsIn(GameScenes.IsLabyrinthActive, RunMode.IsWalk) || SanityDirector.Instance != null)
            {
                return;
            }

            SanityDirector.Create(world.Seed);
        }

        /// <summary>
        /// True where the mind frays: a labyrinth, but not the walk, which has no enemies and no
        /// Ono and is meant for looking around (phantom steps, the lens sway and the figure would spoil it).
        /// </summary>
        public static bool RunsIn(bool labyrinthActive, bool walk)
        {
            return labyrinthActive && !walk;
        }
    }
}
