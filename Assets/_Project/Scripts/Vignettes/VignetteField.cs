using System;
using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Decoration.Props;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>
    /// Lays the vignettes of the loaded regions into their dead ends (<see cref="VignetteSites"/>)
    /// once the fragment they lie in is built, takes them away with it, and gives a new region
    /// built by the Shift its own. The ammunition some of them hold can be taken once a run.
    /// <para>
    /// "The gates remember": it also keeps the <see cref="GateMemory"/> of this attempt (the
    /// farthest gate toward the Beacon it got through) and sets a counting stone
    /// (<see cref="GateStones"/>) by every gate where earlier attempts at this world ended.
    /// </para>
    /// </summary>
    public sealed class VignetteField : MonoBehaviour
    {
        private const float Reach = 2.6f;
        private const int AmmoRounds = 2;
        private const int AmmoCap = 14;
        private const string Prompt = "[E]  Amunicja +2";
        private const string AmmoPath = "Supplies/Ammo";

        private static readonly HashSet<long> s_taken = new HashSet<long>();
        private static Func<string> s_prompt;
        private static Func<string> s_previousPrompt;
        private static bool s_hooked;
        private static bool s_inPrompt;
        private static long s_resumeAttempt;

        private readonly Dictionary<Vector2Int, List<VignetteSite>> _plans = new Dictionary<Vector2Int, List<VignetteSite>>();
        private readonly Dictionary<Vector2Int, VegetationField> _light = new Dictionary<Vector2Int, VegetationField>();
        private readonly Dictionary<long, GameObject> _placed = new Dictionary<long, GameObject>();
        private readonly Dictionary<Collider, long> _ammo = new Dictionary<Collider, long>();
        private readonly Dictionary<long, VignetteSite> _sites = new Dictionary<long, VignetteSite>();
        private readonly Dictionary<Vector2Int, List<GateStone>> _stonePlans = new Dictionary<Vector2Int, List<GateStone>>();
        private readonly Dictionary<long, GameObject> _stones = new Dictionary<long, GameObject>();
        private readonly HashSet<long> _present = new HashSet<long>();
        private readonly HashSet<Vector2Int> _loaded = new HashSet<Vector2Int>();
        private readonly List<long> _removed = new List<long>();
        private readonly List<Vector2Int> _stale = new List<Vector2Int>();
        private PlayerCharacter _player;
        private VignetteBuilder _builder;
        private Collider _looking;
        private bool _dirty = true;
        private bool _attemptBegun;

        public static VignetteField Instance { get; private set; }

        /// <summary>The ammunition taken from vignettes this run, for the save.</summary>
        public static void CopyTaken(List<long> into)
        {
            into.Clear();
            into.AddRange(s_taken);
        }

        /// <summary>The attempt at the gates this run is, for the save; 0 before it has begun.</summary>
        public static long CurrentAttempt => GateMemory.Ledger.Current;

        /// <summary>Vignettes standing in the loaded part of the world.</summary>
        public int Count => _placed.Count;

        /// <summary>Counting stones standing by gates in the loaded part of the world.</summary>
        public int StoneCount => _stones.Count;

        /// <summary>The vignettes standing now, for tools and screenshots.</summary>
        public IEnumerable<VignetteSite> Placed
        {
            get
            {
                foreach (long id in _placed.Keys)
                {
                    yield return _sites[id];
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            PlayerCharacter.Spawned -= Equip;
            PlayerCharacter.Spawned += Equip;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_taken.Clear();
            s_resumeAttempt = 0;
            s_prompt = null;
            s_previousPrompt = null;
            s_hooked = false;
            s_inPrompt = false;
            Instance = null;
        }

        private static void Equip(PlayerCharacter player)
        {
            if (RunMode.IsWalk || !GameScenes.IsLabyrinthActive || player == null)
            {
                return;
            }

            // A continued run keeps what its save had taken and its attempt at the gates.
            s_resumeAttempt = VignetteContinue.TakeFor(s_taken);
            HookPrompt();
            if (Instance != null)
            {
                Instance._player = player;
                Instance._attemptBegun = false;
                return;
            }

            var field = new GameObject("Vignettes").AddComponent<VignetteField>();
            field._player = player;
        }

        private static void HookPrompt()
        {
            if (s_hooked)
            {
                return;
            }

            s_hooked = true;
            s_prompt ??= CurrentPrompt;
            s_previousPrompt = PlayerSupplies.ExtraPrompt;
            PlayerSupplies.ExtraPrompt = s_prompt;
        }

        private static string CurrentPrompt()
        {
            if (Instance != null && Instance._looking != null)
            {
                return Prompt;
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

        private void Awake()
        {
            var props = Resources.Load<PropSet>(PropSet.ResourcePath);
            VignetteSet set = VignetteSet.Load();
            if (set == null)
            {
                Debug.LogWarning("[Vignettes] Resources/" + VignetteSet.ResourcePath + " is missing; run Tools/Labyrinth/Vignettes/Build Vignette Set. The vignettes show no remains.");
            }

            _builder = new VignetteBuilder(props, set, Resources.Load<GameObject>(AmmoPath), Resources.Load<Material>(AmmoPath + "Surface"));
        }

        private void OnEnable()
        {
            Instance = this;
            WorldEvents.AreaChanged += Refresh;
            WorldEvents.OriginShifted += Shift;
            WorldEvents.Shifted += Rebuilt;
            WorldEvents.RegionChanged += Crossed;
            Refresh();
        }

        private void OnDisable()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            WorldEvents.AreaChanged -= Refresh;
            WorldEvents.OriginShifted -= Shift;
            WorldEvents.Shifted -= Rebuilt;
            WorldEvents.RegionChanged -= Crossed;
            _looking = null;
        }

        private void OnDestroy()
        {
            foreach (GameObject root in _placed.Values)
            {
                if (root != null)
                {
                    Destroy(root);
                }
            }

            foreach (GameObject stone in _stones.Values)
            {
                if (stone != null)
                {
                    Destroy(stone);
                }
            }

            _placed.Clear();
            _stones.Clear();
            _ammo.Clear();
        }

        private void Refresh()
        {
            _dirty = true;
        }

        private void Shift(Vector3 offset)
        {
            foreach (GameObject root in _placed.Values)
            {
                root.transform.position += offset;
            }

            foreach (GameObject stone in _stones.Values)
            {
                if (stone != null)
                {
                    stone.transform.position += offset;
                }
            }

            Refresh();
        }

        // A region the Shift built anew has other dead ends and other vignettes.
        private void Rebuilt(IReadOnlyList<Vector2Int> regions)
        {
            for (int i = 0; i < regions.Count; i++)
            {
                _plans.Remove(regions[i]);
                _stonePlans.Remove(regions[i]);
                _light.Remove(regions[i]);
            }

            Refresh();
        }

        // Through a gate toward the Beacon: the farthest this attempt has got is remembered at once,
        // so quitting counts as much as dying. A jump of more than one region (the player put back
        // on the saved spot after "Kontynuuj") is no gate; GateLedger.Reach turns it away.
        private void Crossed(RegionChange change)
        {
            MazeWorld world = MazeWorld.Instance;
            if (world == null || !change.IsOnward)
            {
                return;
            }

            BeginAttempt(world);
            if (GateMemory.Ledger.Reach(change.Previous, change.Current, change.Depth))
            {
                GateMemory.Save();
            }
        }

        private void BeginAttempt(MazeWorld world)
        {
            if (_attemptBegun)
            {
                return;
            }

            _attemptBegun = true;
            long attempt = s_resumeAttempt != 0 ? s_resumeAttempt : DateTime.UtcNow.Ticks;
            s_resumeAttempt = 0;
            GateMemory.Ledger.Begin(world.Seed, attempt);
            ReloadGateMemory();
        }

        /// <summary>Plans the counting stones again from <see cref="GateMemory"/>, after it changed from outside.</summary>
        public void ReloadGateMemory()
        {
            _stonePlans.Clear();
            foreach (GameObject stone in _stones.Values)
            {
                if (stone != null)
                {
                    Destroy(stone);
                }
            }

            _stones.Clear();
            Refresh();
        }

        private void LateUpdate()
        {
            MazeWorld world = MazeWorld.Instance;
            if (world == null || world.Streamer == null || WorldEvents.Current == null)
            {
                return;
            }

            BeginAttempt(world);
            if (_dirty)
            {
                Sync(world);
            }

            _looking = null;
            if (_player == null || _ammo.Count == 0 || !_player.ControlEnabled || _player.Health.IsDead || Time.timeScale <= 0f)
            {
                return;
            }

            Transform eye = _player.Camera.transform;
            if (!Physics.Raycast(eye.position, eye.forward, out RaycastHit hit, Reach,
                    GameLayers.InteractableMask | GameLayers.WorldMask, QueryTriggerInteraction.Collide)
                || !_ammo.TryGetValue(hit.collider, out long id))
            {
                return;
            }

            _looking = hit.collider;
            if (InteractKey.WasPressed)
            {
                Take(_looking, id);
            }
        }

        private void Take(Collider ammo, long id)
        {
            PistolAmmo pistol = PistolController.Instance != null ? PistolController.Instance.Ammo : null;
            if (pistol == null || pistol.Reserve > AmmoCap)
            {
                return;
            }

            pistol.AddReserve(AmmoRounds);
            s_taken.Add(id);
            _ammo.Remove(ammo);
            _looking = null;
            Destroy(ammo.gameObject);
        }

        private void Sync(MazeWorld world)
        {
            _dirty = false;
            _present.Clear();
            _loaded.Clear();
            foreach (RegionBundle bundle in world.Streamer.Bundles)
            {
                _loaded.Add(bundle.Coordinates);
                if (!_plans.TryGetValue(bundle.Coordinates, out List<VignetteSite> plan))
                {
                    plan = new List<VignetteSite>(2);
                    VignetteSites.Pick(bundle, Light(bundle.Region), plan);
                    _plans.Add(bundle.Coordinates, plan);
                }

                SyncStones(world, bundle);
                for (int i = 0; i < plan.Count; i++)
                {
                    VignetteSite site = plan[i];
                    if (!world.Streamer.IsLoaded(new FragmentKey(site.Region, site.Fragment)))
                    {
                        continue;
                    }

                    _present.Add(site.Id);
                    if (!_placed.ContainsKey(site.Id))
                    {
                        Place(bundle.Region, site);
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
                _light.Remove(region);
            }

            _stale.Clear();
            foreach (Vector2Int region in _stonePlans.Keys)
            {
                if (!_loaded.Contains(region))
                {
                    _stale.Add(region);
                }
            }

            foreach (Vector2Int region in _stale)
            {
                _stonePlans.Remove(region);
            }

            _removed.Clear();
            foreach (long id in _placed.Keys)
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

            _removed.Clear();
            foreach (long id in _stones.Keys)
            {
                if (!_present.Contains(id))
                {
                    _removed.Add(id);
                }
            }

            foreach (long id in _removed)
            {
                if (_stones[id] != null)
                {
                    Destroy(_stones[id]);
                }

                _stones.Remove(id);
            }
        }

        private void SyncStones(MazeWorld world, RegionBundle bundle)
        {
            if (!_stonePlans.TryGetValue(bundle.Coordinates, out List<GateStone> stones))
            {
                stones = new List<GateStone>(1);
                GateStones.Pick(bundle.Region, GateMemory.Ledger, stones);
                _stonePlans.Add(bundle.Coordinates, stones);
            }

            for (int i = 0; i < stones.Count; i++)
            {
                GateStone stone = stones[i];
                if (!world.Streamer.IsLoaded(new FragmentKey(stone.Region, stone.Fragment)))
                {
                    continue;
                }

                _present.Add(stone.Id);
                if (!_stones.ContainsKey(stone.Id))
                {
                    _stones.Add(stone.Id, _builder.BuildGateStone(bundle.Region, Light(bundle.Region), stone, transform));
                }
            }
        }

        private VegetationField Light(RegionData region)
        {
            if (!_light.TryGetValue(region.Coordinates, out VegetationField light))
            {
                light = new VegetationField(region, VegetationSettings.Default);
                _light.Add(region.Coordinates, light);
            }

            return light;
        }

        private void Place(RegionData region, VignetteSite site)
        {
            GameObject root = _builder.Build(region, Light(region), site, transform, s_taken.Contains(site.Id), out Collider ammo);
            _placed.Add(site.Id, root);
            _sites[site.Id] = site;
            if (ammo != null)
            {
                _ammo.Add(ammo, site.Id);
            }
        }

        private void Remove(long id)
        {
            if (!_placed.TryGetValue(id, out GameObject root))
            {
                return;
            }

            foreach (Collider collider in root.GetComponentsInChildren<Collider>(true))
            {
                _ammo.Remove(collider);
            }

            _looking = null;
            Destroy(root);
            _placed.Remove(id);
            _sites.Remove(id);
        }
    }
}
