using System;
using System.Globalization;
using System.IO;
using LabyrinthOfEndless.Core;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The built game's way into the march test. When the process starts with
    /// <c>-labyrinth-march &lt;regions&gt; &lt;speed&gt;</c> (see <see cref="MarchRequest"/>),
    /// the menu stays away, the world generates with its usual seed rules (a seed override
    /// if one was set, else the default seed, exactly like the Editor march menu), and as
    /// soon as the world and the player stand ready the same <see cref="WorldMarch"/> the
    /// Editor runs starts walking. Its report lands in the player profile folder and the
    /// game quits when the march ends. Without the flag none of this exists.
    /// </summary>
    public sealed class MarchBootstrap : MonoBehaviour
    {
        // The Editor march menu gives the player a moment to appear after the world is ready.
        private const float PlayerGraceSeconds = 1f;

        // A world that is not ready by then is reported instead of waited on for ever.
        private const double WorldWaitSeconds = 600d;

        private MarchRequest _request;
        private string _reportDirectory;
        private double _deadline;
        private bool _began;
        private double _quitAt = -1d;
        private int _quitCode;

        /// <summary>The driver of this session, if a march was requested.</summary>
        public static MarchBootstrap Active { get; private set; }

        // Runs before every AfterSceneLoad hook, so the menu already knows to stay away.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            MarchRequest.Current = MarchRequest.FromCommandLine();
            Active = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if (MarchRequest.Current != null)
            {
                Start(MarchRequest.Current);
            }
        }

        /// <summary>
        /// Starts waiting for the world and then marching. This is the one entry both the
        /// command line (through <see cref="Launch"/>) and an Editor script call. False
        /// when a march driver already runs or this is not the Labyrinth scene.
        /// </summary>
        public static bool Start(MarchRequest request)
        {
            if (request == null || Active != null || !Application.isPlaying || !GameScenes.IsLabyrinthActive)
            {
                return false;
            }

            var driver = new GameObject("Build March").AddComponent<MarchBootstrap>();
            driver._request = request;
            driver._reportDirectory = MarchRequest.ReportDirectory(
                Application.isEditor, Application.dataPath, Application.persistentDataPath);
            driver._deadline = Time.realtimeSinceStartupAsDouble + WorldWaitSeconds;
            Active = driver;
            Debug.Log("[WorldMarch] March requested from the command line: " + request
                + ". Report folder: " + driver._reportDirectory);
            return true;
        }

        private void Update()
        {
            if (_quitAt >= 0d)
            {
                if (Time.realtimeSinceStartupAsDouble >= _quitAt)
                {
                    int code = _quitCode;
                    _quitAt = -1d;
                    Application.Quit(code);
                }

                return;
            }

            if (_began)
            {
                return;
            }

            MazeWorld world = MazeWorld.Instance;
            if (world != null && world.IsReady && Camera.main != null && Time.timeSinceLevelLoad >= PlayerGraceSeconds)
            {
                _began = true;
                if (WorldMarch.Begin(_request.Speed, _request.Regions, false, _reportDirectory, OnMarchFinished) == null)
                {
                    Fail("the march could not start although the world reported ready");
                }

                return;
            }

            if (Time.realtimeSinceStartupAsDouble >= _deadline)
            {
                _began = true;
                Fail(string.Format(CultureInfo.InvariantCulture,
                    "the world was not ready within {0:F0} s (world {1}, camera {2})",
                    WorldWaitSeconds, world != null && world.IsReady ? "ready" : "not ready",
                    Camera.main != null ? "present" : "absent"));
            }
        }

        // The march writes its own report (also for its error outcomes) before this runs.
        private void OnMarchFinished(string outcome)
        {
            _quitCode = 0;
            _quitAt = Time.realtimeSinceStartupAsDouble + 1d;
        }

        private void Fail(string reason)
        {
            string line = string.Format(
                CultureInfo.InvariantCulture,
                "[WorldMarch] ERROR: {0}; march of {1} never walked, screen {2}x{3}\n",
                reason, _request, Screen.width, Screen.height);
            Debug.LogWarning(line);
            try
            {
                Directory.CreateDirectory(_reportDirectory);
                File.WriteAllText(Path.Combine(_reportDirectory, MarchRequest.ReportFileName), line);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[WorldMarch] Could not write the error report: " + exception.Message);
            }

            _quitCode = 1;
            _quitAt = Time.realtimeSinceStartupAsDouble + 1d;
        }

        private void OnDestroy()
        {
            if (Active == this)
            {
                Active = null;
            }
        }
    }
}
