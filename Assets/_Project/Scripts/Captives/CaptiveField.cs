using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Combat;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Captives
{
    /// <summary>
    /// Puts the hunters' cages of the loaded regions beside their camp fires
    /// (<see cref="CaptiveSites"/>), lets the player wrench a padlock off by holding E, alerts the
    /// hunters within <see cref="AlertRange"/> and lets the prisoner go. Keeps the freed prisoners
    /// until they are gone. Cages broken open stay open for the rest of the run
    /// (<see cref="CaptiveMemory"/>).
    /// </summary>
    public sealed class CaptiveField : MonoBehaviour
    {
        /// <summary>The grinding of the lock carries this far (Noise.Emit).</summary>
        public const float LockNoiseRadius = 12f;

        /// <summary>Hunters this close to the lock come to look when the player sets to work on it.</summary>
        public const float AlertRange = 20f;

        private const float Reach = 2.4f;
        private const float KeepWorkingReach = 2.9f;
        private const int MaxPlansPerFrame = 1;
        private const int MaxCagesPerFrame = 2;
        private const string PromptLook = "[E]  Przytrzymaj: zerwij kłódkę";
        private const string PromptWork = "[E]  Zrywasz kłódkę…";

        private static CaptiveField s_active;
        private static Func<string> s_prompt;
        private static Func<float> s_progress;
        private static Func<string> s_previousPrompt;
        private static Func<float> s_previousProgress;
        private static bool s_hooked;
        private static bool s_inPrompt;
        private static bool s_inProgress;

        private readonly Dictionary<Vector2Int, (int version, List<CaptiveSite> sites)> _plans = new Dictionary<Vector2Int, (int, List<CaptiveSite>)>();
        private readonly Dictionary<long, CaptiveCage> _cages = new Dictionary<long, CaptiveCage>();
        private readonly Dictionary<Collider, CaptiveCage> _byCollider = new Dictionary<Collider, CaptiveCage>();
        private readonly List<Captive> _freed = new List<Captive>();
        private readonly HashSet<long> _present = new HashSet<long>();
        private readonly HashSet<Vector2Int> _loaded = new HashSet<Vector2Int>();
        private readonly List<long> _removed = new List<long>();
        private readonly List<Vector2Int> _stale = new List<Vector2Int>();
        private readonly RaycastHit[] _hitBuffer = new RaycastHit[8];
        private PlayerCharacter _player;
        private CaptiveResources _resources;
        private EnemyConfig _looks;
        private CaptiveCage _looking;
        private CaptiveCage _working;
        private bool _dirty = true;
        private float _retryAt = float.PositiveInfinity;

        /// <summary>Cages standing in the loaded part of the world.</summary>
        public int CageCount => _cages.Count;

        /// <summary>Prisoners let go who are still about.</summary>
        public IReadOnlyList<Captive> Freed => _freed;

        public IEnumerable<CaptiveCage> Cages => _cages.Values;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Equip;
            PlayerCharacter.Spawned += Equip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_active = null;
            s_prompt = null;
            s_progress = null;
            s_previousPrompt = null;
            s_previousProgress = null;
            s_hooked = false;
            s_inPrompt = false;
            s_inProgress = false;
        }

        private static void Equip(PlayerCharacter player)
        {
            if (RunMode.IsWalk || !GameScenes.IsLabyrinthActive || player == null)
            {
                return;
            }

            // A continued run brings its broken cages from the save; a new run starts clean.
            CaptiveMemory.BeginRun();
            HookPrompt();
            var field = new GameObject("Captives").AddComponent<CaptiveField>();
            field._player = player;
        }

        /// <summary>
        /// Chains the lock prompt in front of whoever set the supplies hint before. Once per Play
        /// session (hooking on every spawn made two chaining fields each other's "previous"); the
        /// re-entry guards cut any cycle another field may close.
        /// </summary>
        public static void HookPrompt()
        {
            if (s_hooked)
            {
                return;
            }

            s_hooked = true;
            s_prompt ??= CurrentPrompt;
            s_progress ??= CurrentProgress;
            s_previousPrompt = PlayerSupplies.ExtraPrompt;
            PlayerSupplies.ExtraPrompt = s_prompt;
            s_previousProgress = PlayerSupplies.ExtraProgress;
            PlayerSupplies.ExtraProgress = s_progress;
        }

        /// <summary>Forgets the prompt hook (tests only; Play resets it on its own).</summary>
        public static void ResetPromptHookForTests()
        {
            s_hooked = false;
            s_previousPrompt = null;
            s_previousProgress = null;
        }

        private static string CurrentPrompt()
        {
            if (s_active != null && s_active._working != null)
            {
                return PromptWork;
            }

            if (s_active != null && s_active._looking != null)
            {
                return PromptLook;
            }

            if (s_inPrompt)
            {
                return string.Empty;
            }

            s_inPrompt = true;
            try
            {
                return s_previousPrompt?.Invoke() ?? string.Empty;
            }
            finally
            {
                s_inPrompt = false;
            }
        }

        private static float CurrentProgress()
        {
            if (s_active != null && (s_active._working != null || s_active._looking != null))
            {
                return s_active._working != null ? s_active._working.Lock.Progress : 0f;
            }

            if (s_inProgress)
            {
                return 0f;
            }

            s_inProgress = true;
            try
            {
                return s_previousProgress?.Invoke() ?? 0f;
            }
            finally
            {
                s_inProgress = false;
            }
        }

        private void Awake()
        {
            _resources = CaptiveResources.Load();
            _looks = Resources.Load<EnemyConfig>(EnemyConfig.ResourcePath);
            if (_resources == null || !_resources.IsComplete)
            {
                Debug.LogWarning("[Captives] Resources/" + CaptiveResources.ResourcePath
                    + " is missing or incomplete; run Tools/Labyrinth/Captives/Build Captive Assets. No cages this run.");
                _resources = null;
            }
        }

        private void OnEnable()
        {
            s_active = this;
            WorldEvents.AreaChanged += Refresh;
            WorldEvents.OriginShifted += Shift;
            WorldEvents.Shifted += OnRegionsRebuilt;
            Refresh();
        }

        private void OnDisable()
        {
            if (s_active == this)
            {
                s_active = null;
            }

            WorldEvents.AreaChanged -= Refresh;
            WorldEvents.OriginShifted -= Shift;
            WorldEvents.Shifted -= OnRegionsRebuilt;
            _looking = null;
            _working = null;
        }

        private void OnDestroy()
        {
            foreach (CaptiveCage cage in _cages.Values)
            {
                if (cage != null)
                {
                    Destroy(cage.gameObject);
                }
            }

            foreach (Captive captive in _freed)
            {
                if (captive != null)
                {
                    Destroy(captive.gameObject);
                }
            }

            _cages.Clear();
            _byCollider.Clear();
            _freed.Clear();
        }

        private void Refresh()
        {
            _dirty = true;
        }

        // A region the Shift rebuilt has a new layout and new ids: plan it again.
        private void OnRegionsRebuilt(IReadOnlyList<Vector2Int> regions)
        {
            for (int i = 0; regions != null && i < regions.Count; i++)
            {
                _plans.Remove(regions[i]);
            }

            Refresh();
        }

        private void Shift(Vector3 offset)
        {
            foreach (CaptiveCage cage in _cages.Values)
            {
                if (cage != null)
                {
                    cage.Shift(offset);
                }
            }

            for (int i = 0; i < _freed.Count; i++)
            {
                if (_freed[i] != null)
                {
                    _freed[i].Shift(offset);
                }
            }

            Refresh();
        }

        private void LateUpdate()
        {
            MazeWorld world = MazeWorld.Instance;
            if (_resources == null || world == null || world.Streamer == null || WorldEvents.Current == null)
            {
                return;
            }

            if (_dirty || Time.time >= _retryAt)
            {
                Sync(world);
            }

            _freed.RemoveAll(c => c == null);
            Interact();
        }

        private void Interact()
        {
            _looking = null;
            if (_player == null || !_player.ControlEnabled || _player.Health.IsDead || Time.timeScale <= 0f || _cages.Count == 0)
            {
                StopWork();
                return;
            }

            Transform eye = _player.Camera.transform;
            int hits = Physics.RaycastNonAlloc(eye.position, eye.forward, _hitBuffer, Reach,
                GameLayers.InteractableMask | GameLayers.WorldMask, QueryTriggerInteraction.Collide);
            CaptiveCage cage = PickLock(_hitBuffer, hits, _byCollider);
            if (cage != null && !cage.Lock.IsOpen)
            {
                _looking = cage;
            }

            if (_working == null && _looking != null && InteractKey.WasPressed)
            {
                _working = _looking;
            }

            if (_working == null)
            {
                return;
            }

            CaptiveCage working = _working;
            Vector3 lockPoint = working.LockPoint;
            bool inReach = (eye.position - lockPoint).sqrMagnitude <= KeepWorkingReach * KeepWorkingReach;
            LockPickStep step = working.Lock.Step(InteractKey.IsPressed, inReach, Time.deltaTime);
            if (step.Started)
            {
                CaptiveEvents.RaiseLockWorkStarted(lockPoint);
                Captive.AlertHunters(lockPoint, AlertRange);
            }

            if (step.Noise)
            {
                Noise.Emit(lockPoint, LockNoiseRadius, _player.gameObject);
                CaptiveEvents.RaiseLockGrind(lockPoint);
            }

            if (step.Stopped)
            {
                CaptiveEvents.RaiseLockWorkStopped(lockPoint);
            }

            if (step.Opened)
            {
                CaptiveMemory.MarkOpened(working.Site.Id);
                Noise.Emit(lockPoint, LockNoiseRadius, _player.gameObject);
                working.BeginOpen();
                _byCollider.Remove(working.LockTrigger);
            }

            if (!working.Lock.IsWorking)
            {
                _working = null;
            }
        }

        /// <summary>
        /// The cage whose lock the ray is on: the nearest lock trigger in <paramref name="hits"/>,
        /// unless something closer that is not part of that cage blocks the view. The cage's own
        /// door collider often sits closer than the small lock trigger on an oblique aim, and must
        /// not hide the padlock the player is looking at.
        /// </summary>
        public static CaptiveCage PickLock(RaycastHit[] hits, int count, Dictionary<Collider, CaptiveCage> byCollider)
        {
            CaptiveCage best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (byCollider != null && byCollider.TryGetValue(hits[i].collider, out CaptiveCage cage)
                    && cage != null && hits[i].distance < bestDistance)
                {
                    best = cage;
                    bestDistance = hits[i].distance;
                }
            }

            if (best == null)
            {
                return null;
            }

            for (int i = 0; i < count; i++)
            {
                Collider other = hits[i].collider;
                if (hits[i].distance < bestDistance && other != null && !other.transform.IsChildOf(best.transform))
                {
                    return null;
                }
            }

            return best;
        }

        private void StopWork()
        {
            if (_working == null)
            {
                return;
            }

            if (_working.Lock.Step(false, false, 0f).Stopped)
            {
                CaptiveEvents.RaiseLockWorkStopped(_working.LockPoint);
            }

            _working = null;
        }

        private void Sync(MazeWorld world)
        {
            _dirty = false;
            _retryAt = float.PositiveInfinity;
            _present.Clear();
            _loaded.Clear();
            int planned = 0;
            int built = 0;
            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                _loaded.Add(bundle.Coordinates);
                if (!_plans.TryGetValue(bundle.Coordinates, out (int version, List<CaptiveSite> sites) plan) || plan.version != bundle.Version)
                {
                    // Planning a region walks all its props: one region a frame.
                    if (planned >= MaxPlansPerFrame)
                    {
                        _dirty = true;
                        KeepPresent(bundle.Coordinates);
                        continue;
                    }

                    planned++;
                    plan = (bundle.Version, CaptiveSites.Plan(bundle));
                    _plans[bundle.Coordinates] = plan;
                }

                foreach (CaptiveSite site in plan.sites)
                {
                    if (!world.Streamer.IsLoaded(new FragmentKey(site.Region, site.Fragment)))
                    {
                        continue;
                    }

                    if (_cages.ContainsKey(site.Id))
                    {
                        _present.Add(site.Id);
                        continue;
                    }

                    if (built >= MaxCagesPerFrame)
                    {
                        _dirty = true;
                        continue;
                    }

                    if (Place(bundle.Region, site))
                    {
                        built++;
                        _present.Add(site.Id);
                    }
                    else
                    {
                        _retryAt = Time.time + 1.5f;
                    }
                }
            }

            _stale.Clear();
            foreach (Vector2Int region in _plans.Keys)
            {
                if (!_loaded.Contains(region))
                {
                    _stale.Add(region);
                }
            }

            foreach (Vector2Int region in _stale)
            {
                _plans.Remove(region);
            }

            _removed.Clear();
            foreach (long id in _cages.Keys)
            {
                if (!_present.Contains(id))
                {
                    _removed.Add(id);
                }
            }

            foreach (long id in _removed)
            {
                Remove(id);
            }
        }

        // A region waiting for its plan keeps the cages it already has.
        private void KeepPresent(Vector2Int region)
        {
            foreach (KeyValuePair<long, CaptiveCage> pair in _cages)
            {
                if (pair.Value != null && pair.Value.Site.Region == region)
                {
                    _present.Add(pair.Key);
                }
            }
        }

        private bool Place(RegionData region, CaptiveSite site)
        {
            Vector3 position = region.RegionToWorld(site.Position);
            if (!FloorAt(position, out float floor))
            {
                return false;
            }

            position.y = floor;
            bool opened = CaptiveMemory.IsOpened(site.Id);
            CaptiveCage cage = CaptiveCage.Build(site, position, site.Rotation, _resources, _looks, transform, opened);
            cage.Released = Adopt;
            if (!opened)
            {
                _byCollider[cage.LockTrigger] = cage;
            }

            _cages.Add(site.Id, cage);
            return true;
        }

        private void Adopt(Captive captive)
        {
            captive.transform.SetParent(transform, true);
            _freed.Add(captive);
        }

        private void Remove(long id)
        {
            if (!_cages.TryGetValue(id, out CaptiveCage cage))
            {
                return;
            }

            _cages.Remove(id);
            if (cage == null)
            {
                return;
            }

            _byCollider.Remove(cage.LockTrigger);
            if (_looking == cage)
            {
                _looking = null;
            }

            if (_working == cage)
            {
                _working = null;
            }

            Destroy(cage.gameObject);
        }

        // The floor under the middle of the cage: the lowest of the four corners and the middle,
        // so no corner hangs over a dip.
        private static bool FloorAt(Vector3 point, out float floor)
        {
            floor = float.MaxValue;
            bool any = false;
            for (int i = 0; i < 5; i++)
            {
                Vector3 probe = point + (i == 0 ? Vector3.zero : new Vector3(i < 3 ? -0.7f : 0.7f, 0f, i % 2 == 0 ? -0.7f : 0.7f));
                if (Physics.Raycast(probe + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, GameLayers.GroundMask,
                        QueryTriggerInteraction.Ignore))
                {
                    floor = Mathf.Min(floor, hit.point.y);
                    any = true;
                }
            }

            return any;
        }
    }
}
