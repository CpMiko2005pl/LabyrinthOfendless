using LabyrinthOfEndless.Core;
using UnityEngine;

namespace LabyrinthOfEndless.Entity
{
    /// <summary>Puts Ono's director into every labyrinth that becomes ready; the scene takes it away again.</summary>
    public static class OnoBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            WorldEvents.Unsubscribe(OnWorldReady);
            WorldEvents.Subscribe(OnWorldReady);
        }

        private static void OnWorldReady(IWorld world)
        {
            if (!GameScenes.IsLabyrinthActive || OnoDirector.Instance != null)
            {
                return;
            }

            OnoDirector.Create(world.Seed);
        }
    }
}
