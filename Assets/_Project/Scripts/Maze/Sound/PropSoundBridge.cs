using LabyrinthOfEndless.Audio;
using LabyrinthOfEndless.Maze.Decoration.Props;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Sound
{
    /// <summary>
    /// Lets the props play their loops through the game's <see cref="CrossfadeLoop"/>. It lives
    /// in an assembly of its own because the Audio assembly already references the Maze one.
    /// </summary>
    public static class PropSoundBridge
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            PropSounds.LoopStarter = StartLoop;
        }

        private static void StartLoop(GameObject host, AudioClip clip, float crossfadeSeconds, float startSeconds, float maxDistance, float volume)
        {
            CrossfadeLoop loop = host.GetComponent<CrossfadeLoop>();
            if (loop == null)
            {
                loop = host.AddComponent<CrossfadeLoop>();
            }

            loop.Volume = volume;
            loop.Play(clip, crossfadeSeconds, startSeconds, maxDistance);
        }
    }
}
