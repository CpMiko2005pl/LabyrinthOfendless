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
            if (!GameScenes.IsLabyrinthActive || SanityDirector.Instance != null)
            {
                return;
            }

            SanityDirector.Create(world.Seed);
        }
    }
}
