using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// Dresses the chambers of a world. The dressing is planned for the whole region when the
    /// first fragment is decorated (so <see cref="WorldProps"/> is complete when the world is
    /// announced), but the props are only built once the world is ready, a few milliseconds a
    /// frame, nearest fragments first. Solid props carve themselves out of the NavMesh.
    /// <para>
    /// Burning fires and dripping water further than <see cref="FireRange"/> from the camera go
    /// quiet and dark; only the nearest fire casts shadows.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PropSystem : MonoBehaviour
    {
        /// <summary>Beyond this distance fires and water lose their lights, embers and sounds, metres.</summary>
        public const float FireRange = 40f;

        /// <summary>Only a fire this close may cast shadows, metres.</summary>
        public const float ShadowRange = 18f;

        private const double BuildBudgetMilliseconds = 2.0;
        private const float CullInterval = 0.2f;
        private const float WaterSoundRange = 16f;
        private const float WaterVolume = 0.35f;

        private static bool s_missingSetLogged;

        private readonly List<(Vector2Int coordinates, Transform root, Vector3 centre)> _pending = new List<(Vector2Int, Transform, Vector3)>();
        private readonly HashSet<GameObject> _startedWater = new HashSet<GameObject>();
        private MazeWorld _world;
        private RegionData _region;
        private ResourceRequest _setRequest;
        private PropSet _set;
        private PropFragmentBuilder _builder;
        private double _startTime;
        private float _nextCull;
        private PropFire _shadowFire;

        public static PropSystem Instance { get; private set; }

        /// <summary>Set to false (before the world starts) to leave the chambers bare.</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>The planned dressing of the region; null before the first fragment.</summary>
        public RegionDressing Plan { get; private set; }

        public bool IsComplete => _builder != null && _pending.Count == 0 && !_builder.IsBuilding;

        public int FragmentsBuilt { get; private set; }

        public double PlanMilliseconds { get; private set; }

        public double BuildMilliseconds { get; private set; }

        public double LongestFrameMilliseconds { get; private set; }

        public double SecondsToComplete { get; private set; }

        /// <summary>The builder, with the counts of what was built so far.</summary>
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
            system._setRequest = Resources.LoadAsync<PropSet>(PropSet.ResourcePath);
            Instance = system;
            return system;
        }

        internal void Enqueue(RegionData region, Vector2Int coordinates, Transform root)
        {
            if (Plan == null)
            {
                var watch = Stopwatch.StartNew();
                _region = region;
                Plan = ChamberDresser.Plan(region);
                PlanMilliseconds = watch.Elapsed.TotalMilliseconds;
                PublishWorldProps();
            }

            Vector3 centre = root.position + new Vector3(MazeMetrics.FragmentSize * 0.5f, 0f, MazeMetrics.FragmentSize * 0.5f);
            _pending.Add((coordinates, root, centre));
        }

        private void PublishWorldProps()
        {
            var crates = new List<Vector3>();
            var fires = new List<Vector3>();
            foreach (PropPlacement prop in Plan.Props)
            {
                if (prop.Kind == PropKind.Crate || prop.Kind == PropKind.CrateLarge)
                {
                    crates.Add(transform.TransformPoint(prop.Position));
                }
                else if (prop.Kind == PropKind.FirePit && prop.Lit)
                {
                    fires.Add(transform.TransformPoint(prop.Position));
                }
            }

            WorldProps.Set(_region.Seed, crates, fires);
        }

        private void Update()
        {
            if (Plan == null || (_world != null && !_world.IsReady))
            {
                return;
            }

            if (_builder == null && !CreateBuilder())
            {
                return;
            }

            Camera viewer = Camera.main;
            Vector3 focus = viewer != null ? viewer.transform.position : transform.TransformPoint(_region.GetNodeCenter(_region.StartNode));

            if (_pending.Count > 0 || _builder.IsBuilding)
            {
                Build(focus);
            }

            if (Time.unscaledTime >= _nextCull)
            {
                _nextCull = Time.unscaledTime + CullInterval;
                CullByDistance(focus);
            }
        }

        private bool CreateBuilder()
        {
            if (_setRequest != null && !_setRequest.isDone)
            {
                return false;
            }

            _set = _setRequest != null ? _setRequest.asset as PropSet : null;
            _setRequest = null;
            if (_set == null || !_set.IsComplete)
            {
                if (!s_missingSetLogged)
                {
                    s_missingSetLogged = true;
                    Debug.Log($"[Props] No complete '{PropSet.ResourcePath}' asset in Resources: the chambers stay bare. Run Tools/Labyrinth/Build Prop Set.");
                }

                enabled = false;
                return false;
            }

            MazeVisualSettings visuals = Resources.Load<MazeVisualSettings>(MazeVisualSettings.ResourcePath);
            Material wall = visuals != null ? visuals.WallMaterial : null;
            var field = new VegetationField(_region, VegetationSystem.SettingsOverride ?? VegetationSettings.Default);
            _builder = new PropFragmentBuilder(Plan, _set, field, wall);
            _startTime = Time.realtimeSinceStartupAsDouble;
            return true;
        }

        private void Build(Vector3 focus)
        {
            var watch = Stopwatch.StartNew();
            while (watch.Elapsed.TotalMilliseconds < BuildBudgetMilliseconds)
            {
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
                        float distance = (_pending[i].centre - focus).sqrMagnitude;
                        if (distance < best)
                        {
                            best = distance;
                            nearest = i;
                        }
                    }

                    (Vector2Int coordinates, Transform root, Vector3 _) = _pending[nearest];
                    _pending.RemoveAt(nearest);
                    if (root == null)
                    {
                        continue;
                    }

                    _builder.Begin(coordinates, root);
                }

                if (!_builder.Step())
                {
                    FragmentsBuilt++;
                }
            }

            double spent = watch.Elapsed.TotalMilliseconds;
            BuildMilliseconds += spent;
            LongestFrameMilliseconds = System.Math.Max(LongestFrameMilliseconds, spent);
            if (IsComplete)
            {
                SecondsToComplete = Time.realtimeSinceStartupAsDouble - _startTime;
                Debug.Log(string.Format(
                    CultureInfo.InvariantCulture,
                    "[Props] {0} fragments dressed {1:F2} s after the world was ready: {2} props ({3} pools), {4} colliders, {5} NavMesh obstacles, {6} renderers, {7} lit fires, {8} triangles at full detail; plan {9:F0} ms, building {10:F0} ms in all, at most {11:F1} ms in one frame.",
                    FragmentsBuilt, SecondsToComplete, _builder.PropCount, _builder.PoolCount, _builder.ColliderCount, _builder.ObstacleCount,
                    _builder.RendererCount, _builder.Fires.Count, _builder.Triangles, PlanMilliseconds, BuildMilliseconds, LongestFrameMilliseconds));
            }
        }

        // Fires within range burn with light, embers and sound; the nearest within the shadow
        // range also throws shadows. Pools within range drip.
        private void CullByDistance(Vector3 viewer)
        {
            PropFire nearest = null;
            float nearestDistance = ShadowRange * ShadowRange;
            float rangeSquared = FireRange * FireRange;
            List<PropFire> fires = _builder.Fires;
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                PropFire fire = fires[i];
                if (fire == null)
                {
                    fires.RemoveAt(i);
                    continue;
                }

                float distance = (fire.transform.position - viewer).sqrMagnitude;
                fire.SetNear(distance < rangeSquared);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = fire;
                }
            }

            if (nearest != _shadowFire)
            {
                if (_shadowFire != null)
                {
                    _shadowFire.SetShadows(false);
                }

                _shadowFire = nearest;
                if (_shadowFire != null)
                {
                    _shadowFire.SetShadows(true);
                }
            }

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

        private void OnDestroy()
        {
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
