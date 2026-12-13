using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>
    /// The march test: carries the player (or, without one, the camera) along the main
    /// routes from region to region toward the Beacon at a set speed, with the world
    /// streaming for real, and measures what that costs. When the wanted number of regions
    /// has been crossed it logs a report and writes it to <c>Logs/world-march-*.txt</c>:
    /// frame times, the main-thread work of the world per frame, how long fragments waited,
    /// object and pool counts, memory and the distance from the origin.
    /// Start it from Tools/Labyrinth/March Test or with <see cref="Begin"/> in Play Mode.
    /// </summary>
    public sealed class WorldMarch : MonoBehaviour
    {
        private const int WorstFrames = 8;
        private const float EyeHeight = 1.7f;
        private const float TurnDegreesPerSecond = 240f;
        private const double SettleSeconds = 40d;

        // A march that has not moved for this long is reported as stalled instead of hanging.
        private const double StallSeconds = 90d;

        // What the player's code logs when the player dies (Player/PlayerDeath).
        private const string DeathLogPrefix = "[Player] Died";

        // The component that runs the player's own movement each frame. The march carries the
        // body itself; left running, the motor would apply gravity between carries, never see
        // the ground at the start of its step (the controller is moved while disabled) and land
        // harder every frame until fall damage kills the walker. The march only knows Core, so
        // it finds the component by name and switches it off for the walk.
        private const string PlayerDriverName = "PlayerCharacter";

        private struct Frame
        {
            public float Milliseconds;
            public float World;
            public float Props;
            public float Vegetation;
            public float Seconds;
            public Vector2Int Region;
            public bool Shifted;
            public bool Collected;
            public float Plan;
            public float Pump;
            public float Landmark;
            public float NavMesh;
            public float Spots;

            public float Work => World + Props + Vegetation;
        }

        private readonly List<float> _frames = new List<float>(1 << 16);
        private readonly List<float> _work = new List<float>(1 << 16);
        private readonly List<Frame> _worst = new List<Frame>();
        private readonly List<Frame> _worstWork = new List<Frame>();
        private readonly List<string> _checkpoints = new List<string>();
        private readonly List<GameObject> _roots = new List<GameObject>();

        private MazeWorld _world;
        private CharacterController _body;
        private Transform _carried;
        private float _speed;
        private int _regionsWanted;
        private Vector2Int _region;
        private int _index;
        private float _along;
        private Quaternion _rotation = Quaternion.identity;
        private int _regionsCrossed;
        private float _metres;
        private double _startedAt;
        private Frame _pending;
        private bool _hasPending;
        private int _skipFrames;
        private int _lastShiftCount;
        private int _lastCollections;
        private int _groundMisses;
        private int _navChecks;
        private int _navMisses;
        private int _waitFrames;
        private int _routeBreaks;
        private bool _keepEnemies;
        private bool _started;
        private double _settleUntil;
        private long _managedAtStart;
        private long _managedLow = long.MaxValue;
        private long _managedHigh;
        private int _collectionsAtStart;
        private int _objectsAtStart;
        private string _countsAtStart;
        private readonly List<MonoBehaviour> _pausedDrivers = new List<MonoBehaviour>();

        // Every enemy body the march switched off, present at the start or spawned later;
        // switched back on when the march ends.
        private readonly List<GameObject> _hiddenEnemies = new List<GameObject>();
        private string _failure;
        private float _progressMetres = -1f;
        private double _progressAt;
        private string _reportDirectory;
        private Action<string> _completed;

        /// <summary>The march that is running, if any.</summary>
        public static WorldMarch Active { get; private set; }

        /// <summary>The report of the last march that finished in this Play session.</summary>
        public static string LastReport { get; private set; }

        public bool IsRunning { get; private set; }

        public int RegionsCrossed => _regionsCrossed;

        /// <summary>
        /// Starts a march from the home region's spawn point. Enemies are switched off unless
        /// asked otherwise: they would be left behind at once, or kill the walker.
        /// </summary>
        /// <param name="speed">Metres per second; the player sprints at 6.</param>
        /// <param name="regions">How many gates to pass.</param>
        /// <param name="reportDirectory">Where the report files go; null keeps the project's Logs folder.</param>
        /// <param name="completed">Called with the outcome once the report is written.</param>
        public static WorldMarch Begin(float speed, int regions, bool keepEnemies = false, string reportDirectory = null, Action<string> completed = null)
        {
            MazeWorld world = MazeWorld.Instance;
            if (world == null || !world.IsReady)
            {
                Debug.LogWarning("[WorldMarch] The world is not ready.");
                return null;
            }

            if (Active != null)
            {
                Active.Abort();
            }

            var march = new GameObject("World March").AddComponent<WorldMarch>();
            march._world = world;
            march._speed = Mathf.Max(0.5f, speed);
            march._regionsWanted = Mathf.Max(1, regions);
            march._keepEnemies = keepEnemies;
            march._reportDirectory = reportDirectory;
            march._completed = completed;
            march._settleUntil = Time.realtimeSinceStartupAsDouble + SettleSeconds;
            Active = march;
            return march;
        }

        /// <summary>Stops the march and reports what has been measured so far.</summary>
        public void Abort()
        {
            if (IsRunning)
            {
                Finish("aborted");
            }
            else if (!_started)
            {
                _started = true;
                Active = null;
                Destroy(gameObject);
            }
        }

        private void StartMarch(bool keepEnemies)
        {
            // A Shift in the middle of a measurement would only blur it.
            WorldShifts.Enabled = false;
            Camera camera = Camera.main;
            if (camera != null)
            {
                _body = camera.GetComponentInParent<CharacterController>();
                _carried = _body != null ? _body.transform : camera.transform;
            }
            else
            {
                _carried = new GameObject("World March Walker").transform;
                _world.ViewerOverride = _carried;
            }

            // The walker is carried, so the player's own movement and everything that hurts it stop.
            if (_body != null)
            {
                foreach (MonoBehaviour behaviour in _body.GetComponentsInParent<MonoBehaviour>())
                {
                    if (behaviour != null && behaviour.enabled && behaviour.GetType().Name == PlayerDriverName)
                    {
                        behaviour.enabled = false;
                        _pausedDrivers.Add(behaviour);
                    }
                }

                if (_pausedDrivers.Count == 0)
                {
                    Debug.LogWarning("[WorldMarch] Found no " + PlayerDriverName + " on the walker; its own movement keeps running.");
                }
            }

            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            _progressAt = Time.realtimeSinceStartupAsDouble;

            if (!keepEnemies)
            {
                HideAllEnemiesNow();
            }

            _region = _world.PlayerRegion;
            _index = 0;
            _along = 0f;
            _rotation = _world.PlayerSpawnRotation;
            _lastShiftCount = _world.OriginShiftCount;
            _world.Streamer.ResetStatistics();
            VegetationSystem.Instance?.ResetStatistics();
            PropSystem.Instance?.ResetStatistics();

            GC.Collect();
            _managedAtStart = GC.GetTotalMemory(false);
            _collectionsAtStart = GC.CollectionCount(0);
            _objectsAtStart = CountObjects();
            _countsAtStart = Counts();
            _startedAt = Time.realtimeSinceStartupAsDouble;
            _skipFrames = 3;
            IsRunning = true;
            Checkpoint("start");
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[WorldMarch] Marching through {0} regions at {1:F1} m/s.", _regionsWanted, _speed));
        }

        // Switches off every enemy body that stands now; LateUpdate keeps sweeping, because
        // spawning does not stop for the march: a Lost, a hunter or a lookout placed after the
        // start would otherwise hunt the walker (at a slow march speed it would even catch it).
        private void HideAllEnemiesNow()
        {
            foreach (NavMeshAgent agent in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
            {
                HideEnemyForMarch(agent.gameObject, _hiddenEnemies);
            }
        }

        /// <summary>
        /// Switches an enemy body off for a march and remembers it for the restore. False for
        /// a missing or already inactive body: what was off before the march stays off.
        /// </summary>
        public static bool HideEnemyForMarch(GameObject enemy, List<GameObject> tracked)
        {
            if (enemy == null || tracked == null || !enemy.activeSelf || tracked.Contains(enemy))
            {
                return false;
            }

            enemy.SetActive(false);
            tracked.Add(enemy);
            return true;
        }

        /// <summary>Switches every body a march hid back on and forgets them.</summary>
        public static void RestoreEnemiesAfterMarch(List<GameObject> tracked)
        {
            if (tracked == null)
            {
                return;
            }

            foreach (GameObject enemy in tracked)
            {
                if (enemy != null)
                {
                    enemy.SetActive(true);
                }
            }

            tracked.Clear();
        }

        // The march starts once the surroundings of the spawn point have been built in full:
        // what is measured is walking, not the end of the loading.
        private bool Settled()
        {
            if (Time.realtimeSinceStartupAsDouble >= _settleUntil)
            {
                return true;
            }

            return Time.timeSinceLevelLoad > 2f && _world.Streamer.PendingCount == 0 && _world.Landmarks.PendingCount == 0 && !_world.Navigation.IsBuilding
                && (PropSystem.Instance == null || PropSystem.Instance.PendingCount == 0)
                && (VegetationSystem.Instance == null || VegetationSystem.Instance.PendingCount == 0);
        }

        private void Update()
        {
            if (!IsRunning)
            {
                if (!_started && _world != null && _world.IsReady && Settled())
                {
                    _started = true;
                    StartMarch(_keepEnemies);
                }

                return;
            }

            if (_world == null || !_world.IsReady)
            {
                Finish("ERROR: the world went away");
                return;
            }

            if (_failure != null)
            {
                Finish("ERROR: " + _failure);
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            if (_metres > _progressMetres + 0.5f)
            {
                _progressMetres = _metres;
                _progressAt = now;
            }
            else if (now - _progressAt > StallSeconds)
            {
                Finish(string.Format(CultureInfo.InvariantCulture, "ERROR: stalled, no progress for {0:F0} s in region {1} (waiting for the next region {2} frames)", now - _progressAt, _region, _waitFrames));
                return;
            }

            if (!Walk(out Vector3 position, out Vector3 forward))
            {
                return;
            }

            if (forward.sqrMagnitude > 0.0001f)
            {
                _rotation = Quaternion.RotateTowards(_rotation, Quaternion.LookRotation(forward, Vector3.up), TurnDegreesPerSecond * Time.deltaTime);
            }

            Carry(position);

            // The ground must be there before the walker is.
            if (!Physics.Raycast(position + Vector3.up, Vector3.down, 3f, GameLayers.GroundMask))
            {
                if (_groundMisses++ == 0)
                {
                    Debug.LogWarning(string.Format(CultureInfo.InvariantCulture, "[WorldMarch] No ground under the walker at {0} in region {1}.", position, _region));
                }
            }

            if (Time.frameCount % 30 == 0)
            {
                _navChecks++;
                if (!NavMesh.SamplePosition(position, out _, 2f, NavMesh.AllAreas))
                {
                    _navMisses++;
                }
            }

            if (_regionsCrossed >= _regionsWanted)
            {
                Finish("finished");
            }
        }

        // Moves the walker on along the route; false while the next region is not known yet.
        private bool Walk(out Vector3 position, out Vector3 forward)
        {
            float step = _speed * Time.deltaTime;
            while (true)
            {
                Vector3 from = Point(_region, _index);
                if (!Next(out Vector2Int nextRegion, out int nextIndex, out Vector3 to))
                {
                    _waitFrames++;
                    position = from;
                    forward = Vector3.zero;
                    Carry(from);
                    return false;
                }

                float length = Vector3.Distance(from, to);
                if (_along + step < length || length < 0.001f && step <= 0f)
                {
                    _along += step;
                    _metres += step;
                    position = Vector3.Lerp(from, to, length > 0.001f ? _along / length : 0f);
                    forward = to - from;
                    return true;
                }

                float used = length - _along;
                step -= used;
                _metres += used;
                _along = 0f;
                if (nextRegion != _region)
                {
                    if (length > MazeMetrics.NodePitch + 0.5f)
                    {
                        _routeBreaks++;
                    }

                    _regionsCrossed++;
                    _region = nextRegion;
                    Checkpoint("region " + _regionsCrossed);
                    if (_regionsCrossed >= _regionsWanted)
                    {
                        position = to;
                        forward = to - from;
                        _index = nextIndex;
                        return true;
                    }
                }

                _index = nextIndex;
            }
        }

        private Vector3 Point(Vector2Int region, int index)
        {
            RegionData data = _world.Streamer.GetBundleNow(region).Region;
            return data.RegionToWorld(data.GetNodeCenter(data.MainRoute[index]));
        }

        // The point after the current one: further along this region's route, or the first
        // point of the route of the region to the north, which starts at the shared gate.
        private bool Next(out Vector2Int region, out int index, out Vector3 point)
        {
            RegionData data = _world.Streamer.GetBundleNow(_region).Region;
            if (_index + 1 < data.MainRoute.Count)
            {
                region = _region;
                index = _index + 1;
                point = data.RegionToWorld(data.GetNodeCenter(data.MainRoute[index]));
                return true;
            }

            region = _region + new Vector2Int(0, 1);
            index = 0;
            RegionBundle next = _world.Streamer.GetBundle(region);
            if (next == null)
            {
                point = default;
                return false;
            }

            point = next.Region.RegionToWorld(next.Region.GetNodeCenter(next.Region.MainRoute[0]));
            return true;
        }

        private void Carry(Vector3 position)
        {
            if (_body != null)
            {
                _body.enabled = false;
                _carried.SetPositionAndRotation(position, _rotation);
                _body.enabled = true;
            }
            else if (_carried != null)
            {
                _carried.SetPositionAndRotation(position + Vector3.up * EyeHeight, _rotation);
            }
        }

        // Unity reports the length of the previous frame, so the work of a frame is paired
        // with the frame time one frame later.
        private void LateUpdate()
        {
            if (!IsRunning)
            {
                return;
            }

            // Enemies keep being placed during the march; sweep them off again a few times a
            // second. A body placed between sweeps moves well under a metre before it stops,
            // and every spawn stands far from the walker, so it can never reach it.
            if (!_keepEnemies && Time.frameCount % 6 == 0)
            {
                HideAllEnemiesNow();
            }

            if (_skipFrames > 0)
            {
                _skipFrames--;
                _hasPending = false;
            }
            else if (_hasPending)
            {
                _pending.Milliseconds = Time.unscaledDeltaTime * 1000f;
                int collections = GC.CollectionCount(0);
                _pending.Collected = collections != _lastCollections;
                _lastCollections = collections;
                _frames.Add(_pending.Milliseconds);
                _work.Add(_pending.Work);
                Keep(_worst, _pending, _pending.Milliseconds, false);
                Keep(_worstWork, _pending, _pending.Work, true);
            }

            if (_skipFrames > 0)
            {
                return;
            }

            _pending = new Frame
            {
                World = (float)_world.LastFrameMilliseconds,
                Plan = (float)_world.LastPlanMilliseconds,
                Pump = (float)_world.LastPumpMilliseconds,
                Landmark = (float)_world.LastLandmarkMilliseconds,
                NavMesh = (float)_world.LastNavMeshMilliseconds,
                Spots = (float)_world.LastSpotsMilliseconds,
                Props = PropSystem.Instance != null ? (float)PropSystem.Instance.LastFrameMilliseconds : 0f,
                Vegetation = VegetationSystem.Instance != null ? (float)VegetationSystem.Instance.LastFrameMilliseconds : 0f,
                Seconds = (float)(Time.realtimeSinceStartupAsDouble - _startedAt),
                Region = _region,
                Shifted = _world.OriginShiftCount != _lastShiftCount,
            };
            _lastShiftCount = _world.OriginShiftCount;
            if (!_hasPending)
            {
                _lastCollections = GC.CollectionCount(0);
            }

            _hasPending = true;

            long managed = GC.GetTotalMemory(false);
            _managedLow = Math.Min(_managedLow, managed);
            _managedHigh = Math.Max(_managedHigh, managed);
        }

        private static void Keep(List<Frame> worst, Frame frame, float value, bool byWork)
        {
            if (worst.Count >= WorstFrames && value <= (byWork ? worst[worst.Count - 1].Work : worst[worst.Count - 1].Milliseconds))
            {
                return;
            }

            int at = worst.Count;
            while (at > 0 && value > (byWork ? worst[at - 1].Work : worst[at - 1].Milliseconds))
            {
                at--;
            }

            worst.Insert(at, frame);
            if (worst.Count > WorstFrames)
            {
                worst.RemoveAt(worst.Count - 1);
            }
        }

        // Counting takes a moment, so the frames around a checkpoint are left out of the statistics.
        private void Checkpoint(string label)
        {
            _checkpoints.Add(string.Format(
                CultureInfo.InvariantCulture,
                "  {0,-10} {1,6:F0} s {2,6:F0} m  managed {3,6:F1} MB  native {4,7:F1} MB  scene objects {5,6}  {6}",
                label, Time.realtimeSinceStartupAsDouble - _startedAt, _metres, GC.GetTotalMemory(false) / 1048576.0,
                Profiler.GetTotalAllocatedMemoryLong() / 1048576.0, CountObjects(), Counts()));
            _skipFrames = Math.Max(_skipFrames, 2);
        }

        private int CountObjects()
        {
            int count = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                SceneManager.GetSceneAt(i).GetRootGameObjects(_roots);
                foreach (GameObject root in _roots)
                {
                    count += root.transform.hierarchyCount;
                }
            }

            return count;
        }

        private string Counts()
        {
            WorldStreamer streamer = _world.Streamer;
            PropFragmentBuilder props = PropSystem.Instance != null ? PropSystem.Instance.Builder : null;
            VegetationSystem vegetation = VegetationSystem.Instance;
            return string.Format(
                CultureInfo.InvariantCulture,
                "fragments {0} loaded/{1} made/{2} pooled, regions {3}, props {4} active/{5} made/{6} pooled, vegetation {7} bound/{8} made/{9} pooled, landmarks {10} active/{11} made, far walls {12} shown/{13} made",
                streamer.LoadedFragments.Count, streamer.CreatedFragmentCount, streamer.PooledFragmentCount, streamer.Bundles.Count,
                props != null ? props.ActiveCount : 0, props != null ? props.CreatedCount : 0, props != null ? props.PooledCount : 0,
                vegetation != null ? vegetation.Fragments.Count : 0, vegetation != null ? vegetation.CreatedCount : 0, vegetation != null ? vegetation.PooledCount : 0,
                _world.Landmarks.ActiveCount, _world.Landmarks.CreatedCount, _world.FarWalls.VisibleCount, _world.FarWalls.CreatedCount);
        }

        // The player died or its death screen opened anyway: end the march with an error
        // instead of walking a corpse (or waiting for a key press) for ever.
        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (_failure == null && message != null && message.StartsWith(DeathLogPrefix, StringComparison.Ordinal))
            {
                _failure = "the walker died (" + message + ")";
            }
        }

        private void ReleaseWalker()
        {
            RestoreEnemiesAfterMarch(_hiddenEnemies);
            Application.logMessageReceived -= OnLog;
            foreach (MonoBehaviour behaviour in _pausedDrivers)
            {
                if (behaviour != null)
                {
                    behaviour.enabled = true;
                }
            }

            _pausedDrivers.Clear();
        }

        private void Finish(string outcome)
        {
            IsRunning = false;
            ReleaseWalker();
            Checkpoint("end");
            double seconds = Time.realtimeSinceStartupAsDouble - _startedAt;
            long managedRaw = GC.GetTotalMemory(false);
            int collections = GC.CollectionCount(0) - _collectionsAtStart;
            GC.Collect();
            long managedEnd = GC.GetTotalMemory(false);

            WorldStreamer streamer = _world.Streamer;
            var sorted = new List<float>(_frames);
            sorted.Sort();
            var sortedWork = new List<float>(_work);
            sortedWork.Sort();
            int over8 = 0;
            int over8Streaming = 0;
            int over16 = 0;
            int workOver2 = 0;
            int workOver8 = 0;
            int busy = 0;
            double workSum = 0d;
            for (int i = 0; i < _frames.Count; i++)
            {
                if (_frames[i] > 8f)
                {
                    over8++;
                    if (_work[i] >= 2f)
                    {
                        over8Streaming++;
                    }
                }

                if (_frames[i] > 16f)
                {
                    over16++;
                }

                if (_work[i] > 2f)
                {
                    workOver2++;
                }

                if (_work[i] > 8f)
                {
                    workOver8++;
                }

                if (_work[i] > 0.25f)
                {
                    busy++;
                }

                workSum += _work[i];
            }

            CultureInfo ci = CultureInfo.InvariantCulture;
            var report = new StringBuilder();
            report.AppendFormat(ci, "[WorldMarch] {0}: {1} regions crossed, {2:F0} m in {3:F0} s at {4:F1} m/s, world seed {5}, screen {6}x{7}\n",
                outcome, _regionsCrossed, _metres, seconds, _speed, _world.Seed, Screen.width, Screen.height);
            report.AppendFormat(ci, "frames {0}: median {1:F2} ms, p95 {2:F2}, p99 {3:F2}, p99.9 {4:F2}, max {5:F2}; over 8 ms: {6} (with 2 ms or more of world work: {7}), over 16 ms: {8}\n",
                _frames.Count, Percentile(sorted, 0.5f), Percentile(sorted, 0.95f), Percentile(sorted, 0.99f), Percentile(sorted, 0.999f), Percentile(sorted, 1f), over8, over8Streaming, over16);
            report.AppendFormat(ci, "world work on the main thread per frame (streaming, props, vegetation, landmarks, NavMesh bookkeeping, origin shift): mean {0:F3} ms, median {1:F2}, p95 {2:F2}, p99 {3:F2}, p99.9 {4:F2}, max {5:F2}; frames with any work: {6}, over 2 ms: {7}, over 8 ms: {8}\n",
                _frames.Count > 0 ? workSum / _frames.Count : 0d, Percentile(sortedWork, 0.5f), Percentile(sortedWork, 0.95f), Percentile(sortedWork, 0.99f), Percentile(sortedWork, 0.999f), Percentile(sortedWork, 1f), busy, workOver2, workOver8);
            report.Append("slowest frames:\n");
            AppendFrames(report, _worst);
            report.Append("frames with the most world work:\n");
            AppendFrames(report, _worstWork);
            report.AppendFormat(ci, "fragments: {0} loaded, {1} released, {2} built in a hurry on the main thread; waited {3:F2} s on average, {4:F2} s at most, between being wanted and standing; pump {5:F0} ms in total ({6:F2} ms a fragment), longest pump {7:F2} ms; the streaming thread took {8:F1} ms to fill and {9:F1} ms to bake a fragment\n",
                streamer.LoadCount, streamer.UnloadCount, streamer.UrgentCount, streamer.MeasuredLoadCount > 0 ? streamer.TotalWaitSeconds / streamer.MeasuredLoadCount : 0d, streamer.LongestWaitSeconds,
                streamer.PumpMilliseconds, streamer.LoadCount > 0 ? streamer.PumpMilliseconds / streamer.LoadCount : 0d, streamer.LongestPumpMilliseconds,
                streamer.WorkerFillMilliseconds, streamer.WorkerBakeMilliseconds);
            report.AppendFormat(ci, "regions generated on the worker: {0} ({1:F0} ms each on average); NavMesh rebuilt {2} times in the background, last build {3:F0} ms, longest main-thread start {4:F2} ms; origin shifted {5} times (longest {7:F2} ms on the main thread), farthest from the origin {6:F0} m\n",
                streamer.RegionsGenerated, streamer.RegionsGenerated > 0 ? streamer.RegionMilliseconds / streamer.RegionsGenerated : 0d, _world.Navigation.BuildCount, _world.Navigation.LastBuildMilliseconds,
                _world.Navigation.LongestStartMilliseconds, _world.OriginShiftCount, _world.MaxViewerDistanceFromOrigin, _world.LongestShiftMilliseconds);
            if (PropSystem.Instance != null)
            {
                report.AppendFormat(ci, "props: longest build step {0:F2} ms ({1}); vegetation: longest upload {2:F2} ms; landmarks: longest build {3:F2} ms\n",
                    PropSystem.Instance.LongestStepMilliseconds, PropSystem.Instance.LongestStep,
                    VegetationSystem.Instance != null ? VegetationSystem.Instance.LongestUploadMilliseconds : 0d, _world.Landmarks.LongestBuildMilliseconds);
            }

            report.AppendFormat(ci, "walker: frames without ground underfoot {0}, NavMesh missing under it in {1} of {2} checks, frames spent waiting for the next region {3}, route breaks at gates {4}\n",
                _groundMisses, _navMisses, _navChecks, _waitFrames, _routeBreaks);
            report.AppendFormat(ci, "managed memory: {0:F1} MB at the start and {1:F1} MB at the end, both after a collection ({2:F1} MB before it); between {3:F1} and {4:F1} MB during the march, {5} collections\n",
                _managedAtStart / 1048576.0, managedEnd / 1048576.0, managedRaw / 1048576.0, _managedLow / 1048576.0, _managedHigh / 1048576.0, collections);
            report.AppendFormat(ci, "scene objects: {0} at the start, {1} at the end\n", _objectsAtStart, CountObjects());
            report.Append("checkpoints:\n");
            foreach (string line in _checkpoints)
            {
                report.Append(line).Append('\n');
            }

            LastReport = report.ToString();
            Debug.Log(LastReport);
            try
            {
                string folder = _reportDirectory ?? Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "world-march-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", ci) + ".txt"), LastReport);
                File.WriteAllText(Path.Combine(folder, MarchRequest.ReportFileName), LastReport);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[WorldMarch] Could not write the report: " + exception.Message);
            }

            if (Active == this)
            {
                Active = null;
            }

            if (_world != null && _world.ViewerOverride == _carried)
            {
                _world.ViewerOverride = null;
            }

            Destroy(gameObject);
            _completed?.Invoke(outcome);
        }

        private static void AppendFrames(StringBuilder report, List<Frame> frames)
        {
            foreach (Frame frame in frames)
            {
                report.AppendFormat(CultureInfo.InvariantCulture, "  {0,7:F2} ms at {1,5:F0} s in region {2},{3}: world {4:F2} ms (plan {9:F2}, pump {10:F2}, landmark {11:F2}, NavMesh {12:F2}, spots and listeners {13:F2}), props {5:F2} ms, vegetation {6:F2} ms{7}{8}\n",
                    frame.Milliseconds, frame.Seconds, frame.Region.x, frame.Region.y, frame.World, frame.Props, frame.Vegetation, frame.Shifted ? " (origin shift)" : string.Empty, frame.Collected ? " (garbage collection)" : string.Empty,
                    frame.Plan, frame.Pump, frame.Landmark, frame.NavMesh, frame.Spots);
            }
        }

        private static float Percentile(List<float> sorted, float share)
        {
            if (sorted.Count == 0)
            {
                return 0f;
            }

            return sorted[Mathf.Clamp(Mathf.CeilToInt(share * sorted.Count) - 1, 0, sorted.Count - 1)];
        }

        private void OnDestroy()
        {
            WorldShifts.Enabled = true;
            ReleaseWalker();
            if (Active == this)
            {
                Active = null;
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = null;
            LastReport = null;
        }
    }
}
