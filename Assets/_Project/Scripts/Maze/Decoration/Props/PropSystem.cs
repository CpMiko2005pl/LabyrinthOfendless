using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Dresses the chambers of the world as it streams. Every loaded fragment is handed over
    /// with the planned dressing of its region (planned on a worker thread together with the
    /// region); its props are built once the world is ready, a millisecond or two a frame,
    /// nearest fragments first. Solid props carve themselves out of the NavMesh. When a
    /// fragment is let go, its props go back to the pools of the <see cref="PropFragmentBuilder"/>.
    /// <para>
    /// <see cref="WorldProps"/> follows: it lists the crates and fires of the fragments that
    /// are loaded right now.
    /// </para>
    /// <para>
    /// Burning fires, braziers, torches and lamps further than <see cref="FireRange"/> from the
    /// camera go quiet and dark, and so does dripping water. Of those within range only the
    /// <see cref="MaxLights"/> that matter most (nearest for the reach of their light) keep a
    /// light, and only the <see cref="MaxShadowLights"/> nearest of those within
    /// <see cref="ShadowRange"/> cast shadows.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropSystem : MonoBehaviour
    {
        /// <summary>Beyond this distance fires and water lose their lights, embers and sounds, metres.</summary>
        public const float FireRange = 40f;

        /// <summary>Only a fire this close may cast shadows, metres.</summary>
        public const float ShadowRange = 18f;

        /// <summary>Most fire lights at once; the rest burn with flames only.</summary>
        public const int MaxLights = 10;

        /// <summary>Most fire lights with shadows at once.</summary>
        public const int MaxShadowLights = 2;

        // Fires whose embers, sound or light may switch on in one light review (CullByDistance).
        private const int MaxSwitchesPerPass = 3;

        private const double BuildBudgetMilliseconds = 1.5;

        // A step is not started when the cost expected of it would take the frame past the
        // budget: the running average of the last steps of the same kind, with this margin.
        private const double StepMargin = 1.15;
        private const double StepAverageWeight = 0.3;

        // While a march measures the world, the slowest frames of the props are kept with what
        // each part of them took, and written to the log when Play ends.
        private const int SlowFramesKept = 12;
        private const double SlowFrameMilliseconds = 1.5;
        private const float CullInterval = 0.2f;
        private const float WaterSoundRange = 16f;
        private const float WaterVolume = 0.35f;
        private const int MaxFields = 8;
        private const string PoolObjectName = "Prop Pool";

        private static bool s_missingSetLogged;

        private readonly Dictionary<Transform, Entry> _byRoot = new Dictionary<Transform, Entry>(64);
        private readonly List<Entry> _entries = new List<Entry>(64);
        private readonly List<Entry> _pending = new List<Entry>(64);
        private readonly Dictionary<RegionData, VegetationField> _fields = new Dictionary<RegionData, VegetationField>(MaxFields);
        private readonly Dictionary<RegionData, RegionDressing> _plans = new Dictionary<RegionData, RegionDressing>(MaxFields);
        private readonly HashSet<GameObject> _startedWater = new HashSet<GameObject>();
        private readonly List<Vector3> _crates = new List<Vector3>(64);
        private readonly List<Vector3> _litFires = new List<Vector3>(32);
        private MazeWorld _world;
        private int _deferredFrames;

        private const double BusyWorldMilliseconds = 1.5;
        private const int MaxDeferredFrames = 4;
        private ResourceRequest _setRequest;
        private PropSet _set;
        private PropFragmentBuilder _builder;
        private Entry _building;
        private Transform _poolRoot;
        private Vector3 _focus;
        private bool _unavailable;
        private bool _listsDirty;
        private bool _loggedComplete;
        private double _startTime;
        private float _nextCull;
        private readonly PropFire[] _chosen = new PropFire[MaxLights];
        private readonly float[] _chosenScore = new float[MaxLights];
        private readonly float[] _chosenDistance = new float[MaxLights];
        private readonly PropFire[] _shadowed = new PropFire[MaxShadowLights];
        private int _worldSeed;
        private readonly Dictionary<string, double> _stepAverage = new Dictionary<string, double>(64);
        private readonly List<KeyValuePair<double, string>> _slowFrames = new List<KeyValuePair<double, string>>(SlowFramesKept + 1);
        private readonly string[] _frameSteps = new string[32];
        private readonly double[] _frameStepTimes = new double[32];
        private int _frameStepCount;
        private double _publishMilliseconds;
        private double _buildMilliseconds;
        private double _cullMilliseconds;

        private sealed class Entry
        {
            public RegionDressing Dressing;
            public Vector2Int Coordinates;
            public Transform Root;
            public Vector3 Centre;
            public PropFragment Part;
        }

        public static PropSystem Instance { get; private set; }

        /// <summary>Set to false (before the world starts) to leave the chambers bare.</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>The dressing of the region handed over most recently; null before the first fragment.</summary>
        public RegionDressing Plan { get; private set; }

        /// <summary>True when every fragment handed over so far is dressed.</summary>
        public bool IsComplete => _builder != null && _pending.Count == 0 && !_builder.IsBuilding;

        /// <summary>Fragments that are loaded as far as the dressing knows.</summary>
        public int FragmentCount => _entries.Count;

        /// <summary>Fragments waiting for their props.</summary>
        public int PendingCount => _pending.Count + (_building != null ? 1 : 0);

        /// <summary>Fragments dressed since the world started.</summary>
        public int FragmentsBuilt { get; private set; }

        /// <summary>Fragments whose dressing was taken apart again.</summary>
        public int FragmentsReleased { get; private set; }

        /// <summary>Time spent planning on the main thread; zero when every plan came with its region.</summary>
        public double PlanMilliseconds { get; private set; }

        public double BuildMilliseconds { get; private set; }

        public double LongestFrameMilliseconds { get; private set; }

        public double SecondsToComplete { get; private set; }

        /// <summary>The longest single building step so far, and what it built.</summary>
        public double LongestStepMilliseconds { get; private set; }

        public string LongestStep { get; private set; } = string.Empty;

        /// <summary>The builder, with the counts of what stands right now and its pools. Null until the prop set is loaded.</summary>
        public PropFragmentBuilder Builder => _builder;

        internal static PropSystem GetOrCreate(GameObject world)
        {
            if (!Enabled)
            {
                return null;
            }

            if (Instance != null && Instance.gameObject == world)
            {
                return Instance;
            }

            var system = world.AddComponent<PropSystem>();
            system._world = world.GetComponent<MazeWorld>();
            system._focus = world.transform.position;
            if (Application.isPlaying)
            {
                system._setRequest = Resources.LoadAsync<PropSet>(PropSet.ResourcePath);
            }

            var pool = new GameObject(PoolObjectName);
            pool.transform.SetParent(world.transform, false);
            pool.SetActive(false);
            system._poolRoot = pool.transform;

            Instance = system;
            return system;
        }

        /// <summary>
        /// The dressing of a region that came without one: planned here, on the calling
        /// thread, and remembered while the region is in use.
        /// </summary>
        internal RegionDressing PlanFor(RegionData region)
        {
            if (!_plans.TryGetValue(region, out RegionDressing plan))
            {
                if (_plans.Count >= MaxFields)
                {
                    _plans.Clear();
                }

                var watch = Stopwatch.StartNew();
                plan = ChamberDresser.Plan(region);
                PlanMilliseconds += watch.Elapsed.TotalMilliseconds;
                _plans.Add(region, plan);
            }

            return plan;
        }

        /// <summary>Queues a loaded fragment for dressing. Main thread only.</summary>
        internal void Enqueue(RegionDressing dressing, Vector2Int coordinates, Transform root)
        {
            Entry entry = Add(dressing, coordinates, root);
            if (entry != null && HasAnything(entry))
            {
                if (_pending.Count == 0 && FragmentsBuilt == 0)
                {
                    _startTime = Time.realtimeSinceStartupAsDouble;
                }

                _pending.Add(entry);
            }
        }

        /// <summary>Dresses a fragment at once. For tests and tools; the game uses <see cref="Enqueue"/>.</summary>
        internal PropFragment BuildNow(RegionDressing dressing, Vector2Int coordinates, Transform root)
        {
            Entry entry = Add(dressing, coordinates, root);
            if (entry == null || !HasAnything(entry) || !EnsureBuilder(true))
            {
                return null;
            }

            if (_builder.IsBuilding)
            {
                FinishCurrent();
            }

            entry.Part = _builder.BuildAll(entry.Dressing, FieldFor(entry.Dressing.Region), coordinates, root);
            FragmentsBuilt++;
            PublishWorldProps();
            return entry.Part;
        }

        /// <summary>
        /// Takes back the dressing of a fragment that is being let go, built or not. The props
        /// return to the pools. Main thread only.
        /// </summary>
        internal void Release(Transform root)
        {
            if (root == null || !_byRoot.TryGetValue(root, out Entry entry))
            {
                return;
            }

            _byRoot.Remove(root);
            _entries.Remove(entry);
            _pending.Remove(entry);
            if (_building == entry)
            {
                _builder.Cancel();
                _building = null;
                entry.Part = null;
            }
            else if (entry.Part != null)
            {
                _builder.Release(entry.Part);
                entry.Part = null;
                FragmentsReleased++;
            }

            _listsDirty = true;
        }

        /// <summary>The world has moved by <paramref name="offset"/>; queued work and the published places follow.</summary>
        internal void Shift(Vector3 offset)
        {
            _focus += offset;
            for (int i = 0; i < _entries.Count; i++)
            {
                _entries[i].Centre += offset;
            }

            PublishWorldProps();
        }

        /// <summary>
        /// Loads the prop set if it is not loaded yet and fills the pools with one piece of
        /// every kind. For the loading phase of the world; later it would be a hitch.
        /// </summary>
        public void Prewarm()
        {
            if (Plan != null && EnsureBuilder(true))
            {
                _builder.Prewarm(Plan, FieldFor(Plan.Region));
            }
        }

        /// <summary>Starts the timing statistics afresh.</summary>
        public void ResetStatistics()
        {
            BuildMilliseconds = 0d;
            LongestFrameMilliseconds = 0d;
            LongestStepMilliseconds = 0d;
            LongestStep = string.Empty;
        }

        /// <summary>Refills <see cref="WorldProps"/> now if the loaded fragments have changed since the last time.</summary>
        public void PublishIfChanged()
        {
            if (_listsDirty)
            {
                PublishWorldProps();
            }
        }

        private Entry Add(RegionDressing dressing, Vector2Int coordinates, Transform root)
        {
            if (dressing == null || root == null)
            {
                return null;
            }

            Release(root);
            var entry = new Entry
            {
                Dressing = dressing,
                Coordinates = coordinates,
                Root = root,
                Centre = root.position + new Vector3(MazeMetrics.FragmentSize * 0.5f, 0f, MazeMetrics.FragmentSize * 0.5f),
            };

            _byRoot.Add(root, entry);
            _entries.Add(entry);
            Plan = dressing;
            _worldSeed = dressing.Region.WorldSeed;
            _listsDirty = true;
            return entry;
        }

        private static bool HasAnything(Entry entry)
        {
            return entry.Dressing.GetFragmentProps(entry.Coordinates.x, entry.Coordinates.y).Count > 0
                || entry.Dressing.GetFragmentPools(entry.Coordinates.x, entry.Coordinates.y).Count > 0;
        }

        private VegetationField FieldFor(RegionData region)
        {
            if (!_fields.TryGetValue(region, out VegetationField field))
            {
                // Regions come and go as the player walks; keep only the recent ones.
                if (_fields.Count >= MaxFields)
                {
                    _fields.Clear();
                }

                field = new VegetationField(region, VegetationSystem.SettingsOverride ?? VegetationSettings.Default);
                _fields.Add(region, field);
            }

            return field;
        }

        private void PublishWorldProps()
        {
            _listsDirty = false;
            _crates.Clear();
            _litFires.Clear();
            for (int i = 0; i < _entries.Count; i++)
            {
                Entry entry = _entries[i];
                if (entry.Root == null)
                {
                    continue;
                }

                RegionDressing dressing = entry.Dressing;
                IReadOnlyList<int> props = dressing.GetFragmentProps(entry.Coordinates.x, entry.Coordinates.y);
                if (props.Count == 0)
                {
                    continue;
                }

                // Region space to the scene by way of the fragment's object.
                Vector3 toScene = entry.Root.position - dressing.Region.GetFragmentOrigin(entry.Coordinates.x, entry.Coordinates.y);
                for (int p = 0; p < props.Count; p++)
                {
                    PropPlacement prop = dressing.Props[props[p]];
                    if (prop.Kind == PropKind.Crate || prop.Kind == PropKind.CrateLarge)
                    {
                        _crates.Add(prop.Position + toScene);
                    }
                    else if (prop.Kind == PropKind.FirePit && prop.Lit)
                    {
                        _litFires.Add(prop.Position + toScene);
                    }
                }
            }

            WorldProps.Set(_worldSeed, _crates, _litFires);
        }

        /// <summary>Main-thread time the props took in the last frame.</summary>
        public double LastFrameMilliseconds { get; private set; }

        private void Update()
        {
            long started = Stopwatch.GetTimestamp();
            _publishMilliseconds = 0d;
            _buildMilliseconds = 0d;
            _cullMilliseconds = 0d;
            _frameStepCount = 0;
            Tick();
            LastFrameMilliseconds = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            if (LastFrameMilliseconds > SlowFrameMilliseconds && WorldMarch.Active != null)
            {
                RecordSlowFrame();
            }
        }

        /// <summary>Frames over the budget recorded during the current march, slowest first, with their parts.</summary>
        public IReadOnlyList<KeyValuePair<double, string>> SlowFrames => _slowFrames;

        private void RecordSlowFrame()
        {
            if (_slowFrames.Count == SlowFramesKept && _slowFrames[SlowFramesKept - 1].Key >= LastFrameMilliseconds)
            {
                return;
            }

            var text = new System.Text.StringBuilder(160);
            text.AppendFormat(CultureInfo.InvariantCulture, "{0:F2} ms (frame {1}): publish {2:F2}, build {3:F2}, cull {4:F2}; steps",
                LastFrameMilliseconds, Time.frameCount, _publishMilliseconds, _buildMilliseconds, _cullMilliseconds);
            for (int i = 0; i < _frameStepCount; i++)
            {
                text.AppendFormat(CultureInfo.InvariantCulture, " {0} {1:F2}", _frameSteps[i], _frameStepTimes[i]);
            }

            int slot = _slowFrames.Count;
            while (slot > 0 && _slowFrames[slot - 1].Key < LastFrameMilliseconds)
            {
                slot--;
            }

            _slowFrames.Insert(slot, new KeyValuePair<double, string>(LastFrameMilliseconds, text.ToString()));
            if (_slowFrames.Count > SlowFramesKept)
            {
                _slowFrames.RemoveAt(SlowFramesKept);
            }
        }

        private void LogSlowFrames()
        {
            if (_slowFrames.Count == 0)
            {
                return;
            }

            var text = new System.Text.StringBuilder("[Props] Slowest prop frames of the march:\n");
            foreach (KeyValuePair<double, string> frame in _slowFrames)
            {
                text.Append("  ").Append(frame.Value).Append('\n');
            }

            Debug.Log(text.ToString());
            _slowFrames.Clear();
        }

        private void Tick()
        {
            if (_listsDirty)
            {
                long publishStarted = Stopwatch.GetTimestamp();
                PublishWorldProps();
                _publishMilliseconds = MillisecondsSince(publishStarted);
            }

            if (_unavailable || (_world != null && !_world.IsReady) || !EnsureBuilder(false))
            {
                return;
            }

            Camera viewer = Camera.main;
            if (viewer != null)
            {
                _focus = viewer.transform.position;
            }
            else if (_world != null)
            {
                _focus = _world.ViewerPosition;
            }

            // Publishing the lists of a new region can take a millisecond or two: then the
            // building waits for the next frame.
            if ((_pending.Count > 0 || _builder.IsBuilding) && _publishMilliseconds < BuildBudgetMilliseconds * 0.3)
            {
                // When the world has had its share of this frame already (a NavMesh build
                // started, the origin moved), the props wait for a quieter one, but not for long.
                if (_world != null && _world.LastFrameMilliseconds > BusyWorldMilliseconds && _deferredFrames < MaxDeferredFrames)
                {
                    _deferredFrames++;
                }
                else
                {
                    _deferredFrames = 0;
                    Build(_focus);
                }
            }

            // The lights and sounds are sorted out in a frame the building left light.
            if (Time.unscaledTime >= _nextCull && _buildMilliseconds < BuildBudgetMilliseconds * 0.5)
            {
                _nextCull = Time.unscaledTime + CullInterval;
                long cullStarted = Stopwatch.GetTimestamp();
                CullByDistance(_focus);
                _cullMilliseconds = MillisecondsSince(cullStarted);
            }
        }

        /// <summary>Bark of the dead trees; null while the prop set is still loading or when it is missing.</summary>
        public Material BarkMaterial => EnsureBuilder(false) && _set != null ? _set.BarkMaterial : null;

        private bool EnsureBuilder(bool now)
        {
            if (_builder != null)
            {
                return true;
            }

            if (_unavailable)
            {
                return false;
            }

            if (_setRequest != null && !_setRequest.isDone && !now)
            {
                return false;
            }

            _set = _setRequest != null && _setRequest.isDone ? _setRequest.asset as PropSet : Resources.Load<PropSet>(PropSet.ResourcePath);
            _setRequest = null;
            if (_set == null || !_set.IsComplete)
            {
                if (!s_missingSetLogged)
                {
                    s_missingSetLogged = true;
                    Debug.Log($"[Props] No complete '{PropSet.ResourcePath}' asset in Resources: the chambers stay bare. Run Tools/Labyrinth/Build Prop Set.");
                }

                _unavailable = true;
                return false;
            }

            MazeVisualSettings visuals = Resources.Load<MazeVisualSettings>(MazeVisualSettings.ResourcePath);
            Material wall = visuals != null ? visuals.WallMaterial : null;
            _builder = new PropFragmentBuilder(_set, wall, _poolRoot);
            return true;
        }

        private void FinishCurrent()
        {
            while (_builder.Step())
            {
            }

            _building = null;
            FragmentsBuilt++;
        }

        private static double MillisecondsSince(long timestamp)
        {
            return (Stopwatch.GetTimestamp() - timestamp) * 1000.0 / Stopwatch.Frequency;
        }

        private void Build(Vector3 focus)
        {
            long started = Stopwatch.GetTimestamp(); // a Stopwatch object here would be garbage on every building frame
            string previous = null;
            while (MillisecondsSince(started) < BuildBudgetMilliseconds)
            {
                // The next step is most likely of the kind of the last one; leave it for the
                // next frame if it would not fit in this one.
                if (previous != null && _stepAverage.TryGetValue(previous, out double expected)
                    && MillisecondsSince(started) + expected * StepMargin > BuildBudgetMilliseconds)
                {
                    break;
                }

                if (!_builder.IsBuilding)
                {
                    if (_pending.Count == 0)
                    {
                        break;
                    }

                    int nearest = 0;
                    float best = float.MaxValue;
                    for (int i = 0; i < _pending.Count; i++)
                    {
                        float distance = (_pending[i].Centre - focus).sqrMagnitude;
                        if (distance < best)
                        {
                            best = distance;
                            nearest = i;
                        }
                    }

                    Entry entry = _pending[nearest];
                    _pending.RemoveAt(nearest);
                    if (entry.Root == null)
                    {
                        continue;
                    }

                    _building = entry;
                    double beginAt = MillisecondsSince(started);
                    entry.Part = _builder.Begin(entry.Dressing, FieldFor(entry.Dressing.Region), entry.Coordinates, entry.Root);
                    if (_frameStepCount < _frameSteps.Length)
                    {
                        _frameSteps[_frameStepCount] = "Begin";
                        _frameStepTimes[_frameStepCount] = MillisecondsSince(started) - beginAt;
                        _frameStepCount++;
                    }

                    // A fragment starts with its rubble.
                    previous = "Rubble";
                }

                double before = MillisecondsSince(started);
                bool more = _builder.Step();
                double step = MillisecondsSince(started) - before;
                previous = _builder.LastStep;
                if (step > LongestStepMilliseconds)
                {
                    LongestStepMilliseconds = step;
                    LongestStep = previous;
                }

                _stepAverage[previous] = _stepAverage.TryGetValue(previous, out double average)
                    ? average + (step - average) * StepAverageWeight
                    : step;
                if (_frameStepCount < _frameSteps.Length)
                {
                    _frameSteps[_frameStepCount] = previous;
                    _frameStepTimes[_frameStepCount] = step;
                    _frameStepCount++;
                }

                if (!more)
                {
                    _building = null;
                    FragmentsBuilt++;
                }
            }

            double spent = MillisecondsSince(started);
            _buildMilliseconds = spent;
            BuildMilliseconds += spent;
            LongestFrameMilliseconds = System.Math.Max(LongestFrameMilliseconds, spent);
            if (IsComplete && !_loggedComplete)
            {
                _loggedComplete = true;
                SecondsToComplete = Time.realtimeSinceStartupAsDouble - _startTime;
                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "[Props] The first {0} fragments were dressed {1:F2} s after the first was queued: {2} props ({3} pools), {4} colliders and NavMesh obstacles, {5} renderers, {6} lit fires, {7} triangles at full detail; planning on the main thread {8:F0} ms, building {9:F0} ms in all, at most {10:F1} ms in one frame.",
                    FragmentsBuilt, SecondsToComplete, _builder.PropCount, _builder.PoolCount, _builder.ColliderCount,
                    _builder.RendererCount, _builder.Fires.Count, _builder.Triangles, PlanMilliseconds, BuildMilliseconds, LongestFrameMilliseconds));
            }
        }

        /// <summary>Fires that have a light right now.</summary>
        public int LitLightCount { get; private set; }

        /// <summary>Fire lights that cast shadows right now.</summary>
        public int ShadowLightCount { get; private set; }

        // Fires within range crackle and throw embers. The ones that matter most get a light:
        // nearest for the reach of their light, so a camp fire is lit from further away than a
        // lamp. The nearest lit ones within the shadow range also throw shadows; lamps never do.
        private void CullByDistance(Vector3 viewer)
        {
            float rangeSquared = FireRange * FireRange;
            List<PropFire> fires = _builder.Fires;
            // Flares and other fires with lights of their own take their slots first (Core.FireLightBudget).
            int maxLights = FireLightBudget.Left(MaxLights, FireLightBudget.ReservedLights);
            int maxShadows = FireLightBudget.Left(MaxShadowLights, FireLightBudget.ReservedShadows);
            int chosen = 0;
            int nearChanges = 0;
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                PropFire fire = fires[i];
                if (fire == null)
                {
                    fires.RemoveAt(i);
                    continue;
                }

                float distanceSquared = (fire.transform.position - viewer).sqrMagnitude;
                bool near = distanceSquared < rangeSquared;
                if (near != fire.IsNear && nearChanges < MaxSwitchesPerPass)
                {
                    // Embers and sound start or stop: a few per pass, the rest in the next ones.
                    nearChanges++;
                    fire.SetNear(near);
                }

                if (!near)
                {
                    continue;
                }

                float distance = Mathf.Sqrt(distanceSquared);
                float score = distance / Mathf.Max(1f, fire.Profile.Range);
                if (maxLights == 0)
                {
                    continue;
                }

                int slot = chosen < maxLights ? chosen++ : maxLights;
                if (slot == maxLights)
                {
                    if (score >= _chosenScore[maxLights - 1])
                    {
                        continue;
                    }

                    slot = maxLights - 1;
                }

                // Insertion into the list sorted by score.
                while (slot > 0 && _chosenScore[slot - 1] > score)
                {
                    _chosen[slot] = _chosen[slot - 1];
                    _chosenScore[slot] = _chosenScore[slot - 1];
                    _chosenDistance[slot] = _chosenDistance[slot - 1];
                    slot--;
                }

                _chosen[slot] = fire;
                _chosenScore[slot] = score;
                _chosenDistance[slot] = distance;
            }

            // The nearest of the chosen within the shadow range, lamps aside.
            int shadowed = 0;
            for (int i = 0; i < MaxShadowLights; i++)
            {
                _shadowed[i] = null;
            }

            for (int pick = 0; pick < maxShadows; pick++)
            {
                int best = -1;
                float bestDistance = ShadowRange;
                for (int i = 0; i < chosen; i++)
                {
                    PropFire fire = _chosen[i];
                    if (fire.Style == FireStyle.Lamp || _chosenDistance[i] >= bestDistance || IsShadowed(fire, shadowed))
                    {
                        continue;
                    }

                    best = i;
                    bestDistance = _chosenDistance[i];
                }

                if (best < 0)
                {
                    break;
                }

                _shadowed[shadowed++] = _chosen[best];
            }

            // Lights go out at once (that keeps the budget), but only a few new ones come on per
            // pass: after loading, many fires can enter the range in the same pass.
            int lit = 0;
            int lightsOn = 0;
            for (int i = 0; i < fires.Count; i++)
            {
                PropFire fire = fires[i];
                bool wanted = false;
                for (int c = 0; c < chosen; c++)
                {
                    if (ReferenceEquals(_chosen[c], fire))
                    {
                        wanted = true;
                        break;
                    }
                }

                if (wanted && !fire.IsLit)
                {
                    if (lightsOn >= MaxSwitchesPerPass)
                    {
                        continue;
                    }

                    lightsOn++;
                }

                fire.SetLit(wanted);
                fire.SetShadows(wanted && IsShadowed(fire, shadowed));
                lit += wanted ? 1 : 0;
            }

            for (int i = chosen; i < MaxLights; i++)
            {
                _chosen[i] = null;
            }

            LitLightCount = lit;
            ShadowLightCount = shadowed;

            List<GameObject> water = _builder.WaterSounds;
            for (int i = water.Count - 1; i >= 0; i--)
            {
                GameObject host = water[i];
                if (host == null)
                {
                    water.RemoveAt(i);
                    continue;
                }

                bool near = (host.transform.position - viewer).sqrMagnitude < rangeSquared;
                if (host.activeSelf != near)
                {
                    host.SetActive(near);
                    if (near && _startedWater.Add(host))
                    {
                        float start = _set.WaterLoop != null ? (i * 7.31f) % Mathf.Max(1f, _set.WaterLoop.length) : 0f;
                        PropSounds.StartLoop(host, _set.WaterLoop, 2f, start, WaterSoundRange, WaterVolume);
                    }
                }
            }
        }

        private bool IsShadowed(PropFire fire, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_shadowed[i] == fire)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnDestroy()
        {
            LogSlowFrames();
            _builder?.DestroyOwnedMeshes();
            if (Instance == this)
            {
                Instance = null;
                WorldProps.Clear();
            }
        }

        // Statics survive between Play sessions when domain reload is disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            s_missingSetLogged = false;
        }
    }
}
