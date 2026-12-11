using LabyrinthOfEndless.Maze.Runtime;
using UnityEditor;

namespace LabyrinthOfEndless.Editor
{
    /// <summary>
    /// Remembers, for the current editor session, a seed to play instead of the default one
    /// and hands it to <see cref="MazeWorld.SeedOverride"/> after every domain reload,
    /// including the one that happens when Play Mode starts.
    /// </summary>
    [InitializeOnLoad]
    public static class PlaySeedOverride
    {
        private const string EnabledKey = "LabyrinthOfEndless.PlaySeed.Enabled";
        private const string SeedKey = "LabyrinthOfEndless.PlaySeed.Value";

        static PlaySeedOverride()
        {
            MazeWorld.SeedOverride = Seed;
        }

        /// <summary>The seed the next Play session will use, or null for the default.</summary>
        public static int? Seed
        {
            get
            {
                return SessionState.GetBool(EnabledKey, false) ? SessionState.GetInt(SeedKey, MazeWorld.DefaultSeed) : (int?)null;
            }

            set
            {
                SessionState.SetBool(EnabledKey, value.HasValue);
                if (value.HasValue)
                {
                    SessionState.SetInt(SeedKey, value.Value);
                }

                MazeWorld.SeedOverride = value;
            }
        }
    }
}
