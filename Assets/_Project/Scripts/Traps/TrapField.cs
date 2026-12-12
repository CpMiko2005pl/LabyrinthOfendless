using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Enemies;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Notes;
using LabyrinthOfEndless.Player;
using UnityEngine;

namespace LabyrinthOfEndless.Traps
{
    /// <summary>
    /// The bell lines of the loaded area: the hunters' lines from <see cref="TrapSites"/> near their
    /// camps and the ones the player set, kept in step with the streamed world. Watches who walks
    /// through a line (the player, the Lost, and the hunters only through the player's lines),
    /// and lets the player, crouching, take a line down (hold E) and set it across another passage.
    /// </summary>
    public sealed class TrapField : MonoBehaviour
    {
        /// <summary>How far the player reaches to take a line down.</summary>
        public const float Reach = 2.4f;

        /// <summary>Holding E this long, crouched and still, takes a line down.</summary>
        public const float DisarmSeconds = 1.6f;

        /// <summary>Holding E this long, crouched in a passage, sets a carried line.</summary>
        public const float SetSeconds = 2.2f;

        /// <summary>A passage this close to the player can take a carried line.</summary>
        public const float SetReach = 2.6f;

        /// <summary>Bodies farther than this from a line are not tested against it.</summary>
        private const float BodyRange = 7f;

        /// <summary>A body that moved farther than this in a frame was placed, not walking.</summary>
        private const float MaxStep = 2.5f;

        private const float WallProbe = 3.2f;
        private const float RetrySeconds = 1.5f;

        private static TrapField s_active;
        private static Func<string> s_prompt;
        private static Func<string> s_previousPrompt;
        private static Func<float> s_progress;
        private static Func<float> s_previousProgress;
        private static bool s_hooked;
        private static bool s_inPrompt;
        private static bool s_inProgress;

        // One ready string per number of carried lines, so the prompt does not allocate every frame.
        private static readonly string[] SetPrompts = BuildSetPrompts();

        private readonly Dictionary<long, Tripwire> _lines = new Dictionary<long, Tripwire>();
        private readonly Dictionary<Collider, Tripwire> _byCollider = new Dictionary<Collider, Tripwire>();
        private readonly Dictionary<Vector2Int, List<TrapSite>> _plans = new Dictionary<Vector2Int, List<TrapSite>>();
        private readonly Dictionary<Vector2Int, RegionData> _regions = new Dictionary<Vector2Int, RegionData>();
        private readonly HashSet<long> _present = new HashSet<long>();
        private readonly List<long> _removed = new List<long>();
        private readonly List<Vector2Int> _stalePlans = new List<Vector2Int>();
        private readonly List<Tripwire> _active = new List<Tripwire>();
        private Dictionary<int, Vector3> _enemyPrevious = new Dictionary<int, Vector3>(32);
        private Dictionary<int, Vector3> _enemyNow = new Dictionary<int, Vector3>(32);

        private PlayerCharacter _player;
        private TrapLook _look;
        private Vector3 _playerPrevious;
        private bool _hasPlayerPrevious;
        private bool _dirty = true;
        private float _retryAt = float.PositiveInfinity;
        private int _loggedCount = -1;

        private HoldMode _hold;
        private float _held;
        private Tripwire _holdLine;
        private TrapSite _holdSite;
        private string _prompt = string.Empty;
        private float _progress;
        private string _message = string.Empty;
        private float _messageUntil;

        private enum HoldMode
        {
            None,
            Disarm,
            Set,
        }

        /// <summary>The field of the running game, if any.</summary>
        public static TrapField Active => s_active;

        /// <summary>Lines standing in the scene now.</summary>
        public IReadOnlyList<Tripwire> Lines => _active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Equip;
            PlayerCharacter.Spawned += Equip;
        }

        private static void Equip(PlayerCharacter player)
        {
            if (!GameScenes.IsLabyrinthActive || player == null)
            {
                return;
            }

            TrapMemory.Reset();
            HookHint();
            var field = new GameObject("Bell Lines").AddComponent<TrapField>();
            field._player = player;
        }

        /// <summary>
        /// Chains the bell-line prompt in front of whoever set the supplies hint before (notes,
        /// traders). Once per Play session: hooking again on every spawn made two chaining fields
        /// remember each other as "previous" and recurse forever. The re-entry guards in
        /// <see cref="Prompt"/> and <see cref="Progress"/> also cut any cycle another field may close.
        /// </summary>
        public static void HookHint()
        {
            if (s_hooked)
            {
                return;
            }

            s_hooked = true;
            s_prompt ??= Prompt;
            s_progress ??= Progress;
            s_previousPrompt = PlayerSupplies.ExtraPrompt;
            PlayerSupplies.ExtraPrompt = s_prompt;
            s_previousProgress = PlayerSupplies.ExtraProgress;
            PlayerSupplies.ExtraProgress = s_progress;
        }

        /// <summary>Forgets the hint hook (tests only; Play resets it on its own).</summary>
        public static void ResetHintHookForTests()
        {
            s_hooked = false;
            s_previousPrompt = null;
            s_previousProgress = null;
        }

        private static string Prompt()
        {
            if (s_active != null && s_active._prompt.Length > 0)
            {
                return s_active._prompt;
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

        private static float Progress()
        {
            if (s_active != null && s_active._prompt.Length > 0)
            {
                return s_active._progress;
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

        private static string[] BuildSetPrompts()
        {
            var prompts = new string[TrapMemory.MaxCarried + 1];
            for (int i = 0; i < prompts.Length; i++)
            {
                prompts[i] = $"Przytrzymaj [E]  Zastaw linkę z dzwonkami   ({i})";
            }

            return prompts;
        }

        private void Awake()
        {
            _look = Resources.Load<TrapLook>(TrapLook.ResourcePath);
            if (_look == null || !_look.IsComplete)
            {
                Debug.LogWarning("[Traps] TrapLook is missing; run Tools/Labyrinth/Traps/Build Trap Assets. No bell lines this run.");
            }
        }

        private void OnEnable()
        {
            s_active = this;
            WorldEvents.AreaChanged += MarkDirty;
            WorldEvents.Shifted += OnRegionsShifted;
            WorldProps.Changed += MarkDirty;
            WorldEvents.OriginShifted += Shift;
            TrapMemory.Changed += MarkDirty;
            MarkDirty();
        }

        private void OnDisable()
        {
            if (s_active == this)
            {
                s_active = null;
            }

            WorldEvents.AreaChanged -= MarkDirty;
            WorldEvents.Shifted -= OnRegionsShifted;
            WorldProps.Changed -= MarkDirty;
            WorldEvents.OriginShifted -= Shift;
            TrapMemory.Changed -= MarkDirty;
        }

        private void MarkDirty()
        {
            _dirty = true;
        }

        private void Shift(Vector3 offset)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                _active[i].transform.position += offset;
                _active[i].Shift(offset);
            }

            // Skip one frame of crossing tests rather than move every remembered position.
            _hasPlayerPrevious = false;
            _enemyPrevious.Clear();
            MarkDirty();
        }

        private void LateUpdate()
        {
            MazeWorld world = MazeWorld.Instance;
            if (world == null || world.Streamer == null || WorldEvents.Current == null || _look == null || !_look.IsComplete)
            {
                _prompt = string.Empty;
                return;
            }

            if (_dirty || Time.time >= _retryAt)
            {
                Sync(world);
            }

            WatchBodies();
            Interact(world);
        }

        // ---- Streaming ----

        // Rebuilt regions are out of the streamer already; lines the player set there are lost.
        private void OnRegionsShifted(IReadOnlyList<Vector2Int> regions)
        {
            TrapMemory.ForgetRegions(regions);
            _dirty = true;
        }

        private const int MaxPlansPerFrame = 1;
        private const int MaxLinesPerFrame = 2;
        private int _plannedThisSync;
        private int _createdThisSync;

        private void Sync(MazeWorld world)
        {
            _dirty = false;
            _plannedThisSync = 0;
            _createdThisSync = 0;
            _retryAt = float.PositiveInfinity;
            _present.Clear();
            _regions.Clear();
            RegionData any = null;
            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                _regions[bundle.Coordinates] = bundle.Region;
                any ??= bundle.Region;
            }

            if (any == null)
            {
                return;
            }

            Vector2 start = Absolute(any, world.PlayerSpawnPosition);
            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                if (bundle.FragmentCount == 0)
                {
                    continue;
                }

                if (!_plans.TryGetValue(bundle.Coordinates, out List<TrapSite> plan))
                {
                    // Planning a region walks its whole maze: one region a frame.
                    if (_plannedThisSync >= MaxPlansPerFrame)
                    {
                        _dirty = true;
                        continue;
                    }

                    _plannedThisSync++;
                    plan = TrapSites.Plan(bundle, start);
                    _plans.Add(bundle.Coordinates, plan);
                }

                for (int i = 0; i < plan.Count; i++)
                {
                    if (!TrapMemory.IsRemoved(plan[i].Id) && !TrapMemory.IsPlaced(plan[i].Id))
                    {
                        Ensure(world, bundle.Region, plan[i], TrapOwner.Hunters);
                    }
                }
            }

            IReadOnlyList<TrapSite> placed = TrapMemory.Placed;
            for (int i = 0; i < placed.Count; i++)
            {
                if (_regions.TryGetValue(placed[i].Region, out RegionData region))
                {
                    Ensure(world, region, placed[i], TrapOwner.Player);
                }
            }

            _removed.Clear();
            foreach (KeyValuePair<long, Tripwire> pair in _lines)
            {
                if (!_present.Contains(pair.Key))
                {
                    _removed.Add(pair.Key);
                }
            }

            for (int i = 0; i < _removed.Count; i++)
            {
                Release(_removed[i]);
            }

            _stalePlans.Clear();
            foreach (Vector2Int coordinates in _plans.Keys)
            {
                if (!_regions.ContainsKey(coordinates))
                {
                    _stalePlans.Add(coordinates);
                }
            }

            for (int i = 0; i < _stalePlans.Count; i++)
            {
                _plans.Remove(_stalePlans[i]);
            }

            if (!_dirty && _active.Count != _loggedCount)
            {
                _loggedCount = _active.Count;
                Debug.Log($"[Traps] {_active.Count} bell lines in the loaded area; {TrapMemory.Carried} carried.");
            }
        }

        private void Ensure(MazeWorld world, RegionData region, TrapSite site, TrapOwner owner)
        {
            if (!IsLoaded(world, site))
            {
                _retryAt = Mathf.Min(_retryAt, Time.time + RetrySeconds);
                return;
            }

            if (_lines.TryGetValue(site.Id, out Tripwire line))
            {
                if (line.Owner == owner)
                {
                    _present.Add(site.Id);
                    return;
                }

                Release(site.Id);
            }

            // Building a line takes raycasts and a handful of objects: a few a frame, the rest next frame.
            if (_createdThisSync >= MaxLinesPerFrame)
            {
                _dirty = true;
                return;
            }

            _createdThisSync++;
            if (!Resolve(region, site, out Vector3 a, out Vector3 b))
            {
                return;
            }

            line = Tripwire.Create(_look, site, owner, a, b, transform);
            _lines.Add(site.Id, line);
            _byCollider.Add(line.Body, line);
            _active.Add(line);
            _present.Add(site.Id);
        }

        private void Release(long id)
        {
            if (!_lines.TryGetValue(id, out Tripwire line))
            {
                return;
            }

            _lines.Remove(id);
            if (line != null)
            {
                _byCollider.Remove(line.Body);
                _active.Remove(line);
                Destroy(line.gameObject);
            }
            else
            {
                _active.RemoveAll(l => l == null);
            }

            if (_holdLine == line)
            {
                CancelHold();
            }
        }

        private static bool IsLoaded(MazeWorld world, TrapSite site)
        {
            return world.Streamer.IsLoaded(new FragmentKey(site.Region, FragmentOf(site.Node)))
                && world.Streamer.IsLoaded(new FragmentKey(site.Region, FragmentOf(site.Far)));
        }

        private static Vector2Int FragmentOf(Vector2Int node)
        {
            return new Vector2Int(node.x / MazeMetrics.FragmentNodes, node.y / MazeMetrics.FragmentNodes);
        }

        private static Vector2 Absolute(RegionData region, Vector3 scene)
        {
            Vector3 local = region.WorldToRegion(scene);
            return region.AbsoluteOrigin + new Vector2(local.x, local.z);
        }

        /// <summary>Where the line meets the pillars on either side, on the floor, in the scene.</summary>
        private static bool Resolve(RegionData region, TrapSite site, out Vector3 a, out Vector3 b)
        {
            Vector3 centre = region.RegionToWorld(site.Centre);
            Vector3 across = site.Across;
            float floor = FloorAt(centre);
            var cord = new Vector3(centre.x, floor + TrapCrossing.CordHeight, centre.z);
            a = Pillar(cord, -across);
            b = Pillar(cord, across);
            a.y = FloorAt(a - across * -0.1f);
            b.y = FloorAt(b - across * 0.1f);
            return (b - a).sqrMagnitude > 1f;
        }

        private static Vector3 Pillar(Vector3 from, Vector3 direction)
        {
            if (Physics.Raycast(from, direction, out RaycastHit hit, WallProbe, GameLayers.WallMask, QueryTriggerInteraction.Ignore)
                && hit.distance > 1f)
            {
                return hit.point;
            }

            return from + direction * (MazeMetrics.CellSize * 0.5f);
        }

        private static float FloorAt(Vector3 point)
        {
            float ground;
            if (Physics.Raycast(point + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 5f, GameLayers.GroundMask,
                    QueryTriggerInteraction.Ignore))
            {
                ground = hit.point.y;
            }
            else
            {
                ground = WorldWater.GroundHeightAt(point);
            }

            // Over standing water the line hangs above the surface, not the sunken floor.
            return ground + WorldWater.DepthAt(point);
        }

        // ---- Who walks through ----

        private void WatchBodies()
        {
            if (_player != null && !_player.Health.IsDead)
            {
                Vector3 feet = _player.transform.position;
                if (_hasPlayerPrevious && _active.Count > 0)
                {
                    FirstPersonMotor motor = _player.Motor;
                    bool careful = TrapCrossing.Careful(motor.IsCrouching, motor.PlanarSpeed, _player.MovementSettings.CrouchSpeed);
                    if (!careful)
                    {
                        Tripwire line = Crossed(_playerPrevious, feet, true, false);
                        if (line != null && line.Ring(_player.gameObject))
                        {
                            Notify("Potrąciłeś linkę z dzwonkami");
                        }
                    }
                }

                _playerPrevious = feet;
                _hasPlayerPrevious = true;
            }

            _enemyNow.Clear();
            IReadOnlyList<EnemyCharacter> enemies = EnemyCharacter.All;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyCharacter enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                int id = enemy.GetInstanceID();
                Vector3 feet = enemy.transform.position;
                _enemyNow[id] = feet;
                if (_active.Count > 0 && _enemyPrevious.TryGetValue(id, out Vector3 before))
                {
                    Crossed(before, feet, false, enemy.Faction == EnemyFaction.Hunter)?.Ring(enemy.gameObject);
                }
            }

            (_enemyPrevious, _enemyNow) = (_enemyNow, _enemyPrevious);
        }

        private Tripwire Crossed(Vector3 from, Vector3 to, bool isPlayer, bool isHunter)
        {
            Vector3 step = to - from;
            step.y = 0f;
            if (step.sqrMagnitude < 1e-6f || step.sqrMagnitude > MaxStep * MaxStep)
            {
                return null;
            }

            for (int i = 0; i < _active.Count; i++)
            {
                Tripwire line = _active[i];
                if (!TrapCrossing.Trips(line.Owner, isPlayer, isHunter))
                {
                    continue;
                }

                Vector3 centre = line.Centre;
                float dx = to.x - centre.x;
                float dz = to.z - centre.z;
                if (dx * dx + dz * dz > BodyRange * BodyRange)
                {
                    continue;
                }

                if (TrapCrossing.Crossed(from, to, line.EndA, line.EndB) && TrapCrossing.LowEnough(to.y, centre.y))
                {
                    return line;
                }
            }

            return null;
        }

        // ---- Taking down and setting ----

        private void Interact(MazeWorld world)
        {
            _prompt = string.Empty;
            _progress = 0f;
            if (_player == null || !_player.ControlEnabled || _player.Health.IsDead || Time.timeScale <= 0f
                || JournalReader.HandlesMenuInput)
            {
                CancelHold();
                return;
            }

            FirstPersonMotor motor = _player.Motor;
            bool crouching = motor.IsCrouching;
            bool careful = TrapCrossing.Careful(crouching, motor.PlanarSpeed, _player.MovementSettings.CrouchSpeed);
            Transform eye = _player.Camera.transform;
            Tripwire looking = null;
            bool otherInteractable = false;
            if (Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, Reach,
                    GameLayers.InteractableMask | GameLayers.WorldMask, QueryTriggerInteraction.Collide))
            {
                if (!_byCollider.TryGetValue(hit.collider, out looking))
                {
                    otherInteractable = hit.collider.gameObject.layer == GameLayers.Interactable;
                }
            }

            if (_hold != HoldMode.None)
            {
                Hold(looking, crouching, careful);
            }
            else if (looking != null)
            {
                if (!crouching)
                {
                    _prompt = "[C]  Kucnij, aby rozbroić linkę z dzwonkami";
                }
                else if (TrapMemory.Carried >= TrapMemory.MaxCarried)
                {
                    _prompt = "Nie uniesiesz więcej linek";
                }
                else
                {
                    _prompt = "Przytrzymaj [E]  Rozbrój linkę z dzwonkami";
                    if (InteractKey.WasPressed)
                    {
                        _hold = HoldMode.Disarm;
                        _holdLine = looking;
                        _held = 0f;
                        looking.Tink();
                    }
                }
            }
            else if (!otherInteractable && crouching && TrapMemory.Carried > 0 && FindPassage(world, out TrapSite site))
            {
                _prompt = SetPrompts[Mathf.Clamp(TrapMemory.Carried, 0, SetPrompts.Length - 1)];
                if (InteractKey.WasPressed)
                {
                    _hold = HoldMode.Set;
                    _holdSite = site;
                    _held = 0f;
                }
            }

            if (_hold == HoldMode.None && Time.time < _messageUntil)
            {
                _prompt = _message;
            }
        }

        private void Hold(Tripwire looking, bool crouching, bool careful)
        {
            if (!InteractKey.IsPressed)
            {
                CancelHold();
                return;
            }

            if (_hold == HoldMode.Disarm)
            {
                if (_holdLine == null || looking != _holdLine || !crouching)
                {
                    CancelHold();
                    return;
                }

                if (!careful)
                {
                    // Hurried hands set the bells off.
                    _holdLine.Ring(_player.gameObject);
                    Notify("Dzwonki!");
                    CancelHold();
                    return;
                }

                _held += Time.deltaTime;
                _prompt = "Rozbrajanie linki";
                _progress = _held / DisarmSeconds;
                if (_held >= DisarmSeconds)
                {
                    Tripwire line = _holdLine;
                    CancelHold();
                    if (TrapMemory.TryTake(line.Site, line.Owner))
                    {
                        Release(line.Site.Id);
                        Notify($"Linka z dzwonkami   •   przy sobie {TrapMemory.Carried}");
                    }
                }

                return;
            }

            Vector3 centre = _holdSite.Centre;
            if (!crouching || !_regions.TryGetValue(_holdSite.Region, out RegionData region)
                || Flat(region.RegionToWorld(centre) - _player.transform.position) > SetReach * SetReach)
            {
                CancelHold();
                return;
            }

            _held += Time.deltaTime;
            _prompt = "Zastawianie linki";
            _progress = _held / SetSeconds;
            if (_held >= SetSeconds)
            {
                TrapSite site = _holdSite;
                CancelHold();
                if (TrapMemory.TrySet(site))
                {
                    Sync(MazeWorld.Instance);
                    if (_lines.TryGetValue(site.Id, out Tripwire line))
                    {
                        line.Tink();
                    }

                    Notify(TrapMemory.Carried > 0 ? $"Linka zastawiona   •   przy sobie {TrapMemory.Carried}" : "Linka zastawiona");
                }
            }
        }

        /// <summary>The free passage next to the player that the look points at most, within reach.</summary>
        private bool FindPassage(MazeWorld world, out TrapSite best)
        {
            best = default;
            Vector3 feet = _player.transform.position;
            if (!_regions.TryGetValue(world.RegionAt(feet), out RegionData region))
            {
                return false;
            }

            Vector3 local = region.WorldToRegion(feet);
            Vector3 forward = _player.Camera.transform.forward;
            forward.y = 0f;
            Vector3 aim = local + (forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.zero) * 1.2f;
            var node = new Vector2Int(MazeMetrics.WorldToNode(local.x), MazeMetrics.WorldToNode(local.z));
            float bestScore = float.PositiveInfinity;
            bool found = false;
            for (int side = 0; side < MazeDirections.Count; side++)
            {
                var direction = (MazeDirection)side;
                if (!TrapSites.IsPassage(region, node, direction))
                {
                    continue;
                }

                TrapSite site = TrapSites.Make(region, node, direction, 0);
                if (_lines.ContainsKey(site.Id) || TrapMemory.IsPlaced(site.Id))
                {
                    continue;
                }

                Vector3 centre = site.Centre;
                if (Flat(centre - local) > SetReach * SetReach)
                {
                    continue;
                }

                float score = Flat(centre - aim);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = site;
                    found = true;
                }
            }

            return found;
        }

        private void CancelHold()
        {
            _hold = HoldMode.None;
            _holdLine = null;
            _held = 0f;
        }

        private void Notify(string message)
        {
            _message = message;
            _messageUntil = Time.time + 1.8f;
        }

        private static float Flat(Vector3 v)
        {
            return v.x * v.x + v.z * v.z;
        }

        private void OnDestroy()
        {
            if (s_active == this)
            {
                s_active = null;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_active = null;
            s_previousPrompt = null;
            s_previousProgress = null;
            s_prompt = null;
            s_progress = null;
            s_hooked = false;
            s_inPrompt = false;
            s_inProgress = false;
        }
    }
}
