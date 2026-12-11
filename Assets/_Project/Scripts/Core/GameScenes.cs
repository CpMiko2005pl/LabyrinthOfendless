using UnityEngine.SceneManagement;

namespace LabyrinthOfEndless.Core
{
    /// <summary>
    /// Names of the scenes the game runs in. Systems that build themselves from code
    /// check <see cref="IsLabyrinthActive"/> before doing anything, so they stay out of
    /// test scenes and the template scene.
    /// </summary>
    public static class GameScenes
    {
        /// <summary>The empty scene in which the whole game is created from code.</summary>
        public const string Labyrinth = "Labyrinth";

        public static bool IsLabyrinthActive => SceneManager.GetActiveScene().name == Labyrinth;
    }
}
