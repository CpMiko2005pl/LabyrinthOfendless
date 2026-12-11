using System.Collections;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// Makes the world visible when nothing else does: a fly camera at the spawn point if the
    /// scene has no camera, a plain sun if it has no directional light. It waits two frames
    /// after the world is ready, so the player and the environment get to come first.
    /// </summary>
    internal static class PreviewRig
    {
        public const float EyeHeight = 1.7f;

        private const int FramesToWait = 2;

        public static IEnumerator CreateWhenNeeded(MazeWorld world)
        {
            for (int i = 0; i < FramesToWait; i++)
            {
                yield return null;
            }

            if (world == null)
            {
                yield break;
            }

            if (Camera.allCamerasCount == 0)
            {
                PreviewFlyCamera.Create(world.PlayerSpawnPosition + Vector3.up * EyeHeight, world.PlayerSpawnRotation);
                Debug.Log("[MazeWorld] No camera in the scene: created a preview fly camera (WASD, hold right mouse button to look, Shift fast, Q/E down/up).");
            }

            if (!PreviewSun.DirectionalLightExists())
            {
                PreviewSun.Create();
                Debug.Log("[MazeWorld] No directional light in the scene: created a preview sun and ambient light.");
            }
        }
    }
}
