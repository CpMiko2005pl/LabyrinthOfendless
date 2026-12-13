using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// A request to run the world march without the menu, as the built game gets it from
    /// the command line: <c>-labyrinth-march &lt;regions&gt; &lt;speed&gt;</c>. Parsing is
    /// defensive: a missing flag, missing values or values that do not parse mean no
    /// request at all, and the game starts normally. Numbers that parse but fall outside
    /// the sane range are clamped instead of rejected.
    /// </summary>
    public sealed class MarchRequest
    {
        public const string Flag = "-labyrinth-march";

        public const int DefaultRegions = 2;
        public const float DefaultSpeed = 6f;

        public const int MinRegions = 1;
        public const int MaxRegions = 64;
        public const float MinSpeed = 0.5f;
        public const float MaxSpeed = 60f;

        /// <summary>The report file name, shared with the Editor march.</summary>
        public const string ReportFileName = "world-march-last.txt";

        public MarchRequest(int regions, float speed)
        {
            Regions = Mathf.Clamp(regions, MinRegions, MaxRegions);
            Speed = float.IsNaN(speed) || float.IsInfinity(speed)
                ? DefaultSpeed
                : Mathf.Clamp(speed, MinSpeed, MaxSpeed);
        }

        /// <summary>How many gates to pass, clamped to 1..64.</summary>
        public int Regions { get; }

        /// <summary>Metres per second, clamped to 0.5..60.</summary>
        public float Speed { get; }

        /// <summary>
        /// The request of this process when it was started with the march flag, or null.
        /// <see cref="MarchBootstrap"/> fills it before the first scene loads; the menu
        /// reads it to stay out of the way.
        /// </summary>
        public static MarchRequest Current { get; set; }

        /// <summary>The request of the Editor's short march: 2 regions at sprint speed.</summary>
        public static MarchRequest Default => new MarchRequest(DefaultRegions, DefaultSpeed);

        /// <summary>
        /// Reads the request out of a process argument list. False (and no request) unless
        /// the flag is present and both following values parse; never throws.
        /// </summary>
        public static bool TryParse(string[] arguments, out MarchRequest request)
        {
            request = null;
            if (arguments == null)
            {
                return false;
            }

            for (int i = 0; i < arguments.Length; i++)
            {
                if (!string.Equals(arguments[i], Flag, StringComparison.Ordinal))
                {
                    continue;
                }

                if (i + 2 >= arguments.Length)
                {
                    return false;
                }

                if (!int.TryParse(arguments[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int regions))
                {
                    return false;
                }

                if (!float.TryParse(arguments[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out float speed)
                    || float.IsNaN(speed) || float.IsInfinity(speed))
                {
                    return false;
                }

                request = new MarchRequest(regions, speed);
                return true;
            }

            return false;
        }

        /// <summary>The request of this process from its real command line, or null.</summary>
        public static MarchRequest FromCommandLine()
        {
            try
            {
                return TryParse(Environment.GetCommandLineArgs(), out MarchRequest request) ? request : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Where march reports go. The Editor keeps them in the project's Logs folder (next
        /// to Assets, so <c>Tools/unity.py march</c> finds them as before); the built game
        /// has no project, so its reports land in the player profile folder.
        /// </summary>
        public static string ReportDirectory(bool isEditor, string dataPath, string persistentDataPath)
        {
            if (!isEditor)
            {
                return persistentDataPath;
            }

            DirectoryInfo parent = string.IsNullOrEmpty(dataPath) ? null : Directory.GetParent(dataPath);
            return parent == null ? persistentDataPath : Path.Combine(parent.FullName, "Logs");
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0} regions at {1:F1} m/s", Regions, Speed);
        }
    }
}
