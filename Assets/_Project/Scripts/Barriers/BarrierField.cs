using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Items;
using LabyrinthOfEndless.Maze.Generation;
using LabyrinthOfEndless.Maze.Runtime;
using LabyrinthOfEndless.Player;
using LabyrinthOfEndless.Save;
using LabyrinthOfEndless.Weapons;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers
{
    [DefaultExecutionOrder(-10)]
    public sealed class BarrierField : MonoBehaviour
    {
        private readonly Dictionary<RegionData, List<BarrierSite>> _plans = new();
        private readonly Dictionary<long, PassageGate> _gates = new();
        private readonly Dictionary<long, GateState> _states = new();
        private readonly HashSet<long> _present = new();
        private readonly HashSet<RegionData> _loaded = new();
        private readonly List<RegionData> _stale = new();
        private readonly List<long> _removed = new();
        private BarrierKit _kit;
        private GameObject _gate, _collapse;
        private readonly Dictionary<long, BarrierCollapse> _supports = new();
        private readonly HashSet<long> _fallen = new();
        private PistolController _pistol;
        private bool _restored;
        private PlayerCharacter _player;
        private bool _dirty = true, _announced;
        private string _prompt;
        private float _progress;
        private static bool s_hooked;
        private static BarrierField s_active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            s_hooked = false;
            s_active = null;
            PlayerCharacter.Spawned -= Equip;
            PlayerCharacter.Spawned += Equip;
        }

        private static void Equip(PlayerCharacter player)
        {
            if (RunMode.IsWalk || !GameScenes.IsLabyrinthActive || !player) return;
            s_active = player.gameObject.AddComponent<BarrierField>();
            s_active._player = player;
            if (s_hooked) return;
            s_hooked = true;
            var prompt = PlayerSupplies.ExtraPrompt;
            var progress = PlayerSupplies.ExtraProgress;
            PlayerSupplies.ExtraPrompt = () => s_active && s_active._prompt != null ? s_active._prompt : prompt?.Invoke();
            PlayerSupplies.ExtraProgress = () => s_active && s_active._prompt != null ? s_active._progress : progress?.Invoke() ?? 0;
        }

        private void Awake()
        {
            _kit = Resources.Load<BarrierKit>("Barriers/Kit");
            _gate = Resources.Load<GameObject>("Barriers/Gate");
            _collapse = Resources.Load<GameObject>("Barriers/Collapse");
            GameSaveFile.CheckpointWritten += Save;

            WorldEvents.AreaChanged += Refresh;
            WorldEvents.OriginShifted += Shift;
            WorldEvents.Shifted += Rebuild;
        }

        // Hideouts assigns its callback after scene load. Chain after that assignment.
        private void Start() => SaveContinue.BarSavedDoor += Restore;

        private void OnDestroy()
        {
            GameSaveFile.CheckpointWritten -= Save;
            SaveContinue.BarSavedDoor -= Restore;
            if (_pistol) _pistol.Fired -= OnShot;
            WorldEvents.AreaChanged -= Refresh;
            WorldEvents.OriginShifted -= Shift;
            WorldEvents.Shifted -= Rebuild;
            ClearModels();
        }

        private void Save()
        {
            if (_player && !_player.Health.IsDead && MazeWorld.Instance)
                BarrierCheckpoint.Write(MazeWorld.Instance.Seed, _fallen, _states);
        }

        private void Restore(long hideout)
        {
            if (_restored || !MazeWorld.Instance) return;
            _restored = true;
            BarrierCheckpoint.Read(MazeWorld.Instance.Seed, _fallen, _states);
            _announced = _states.Count > 0;
            ClearModels();
            Refresh();
        }

        private void ClearModels()
        {
            foreach (var support in _supports.Values)
                if (support) Destroy(support.gameObject);
            _supports.Clear();
            foreach (var gate in _gates.Values)
                if (gate) Destroy(gate.gameObject);
            _gates.Clear();
        }

        private void Refresh() => _dirty = true;
        private void Rebuild(IReadOnlyList<Vector2Int> regions) => Refresh();

        private void Shift(Vector3 delta)
        {
            foreach (var gate in _gates.Values)
                if (gate) gate.transform.position += delta;
            foreach (var support in _supports.Values)
                if (support) support.transform.position += delta;
            Refresh();
        }

        private void Sync(WorldStreamer streamer)
        {
            _dirty = false;
            _present.Clear();
            _loaded.Clear();
            foreach (var bundle in streamer.Bundles)
            {
                var region = bundle.Region;
                _loaded.Add(region);
                if (!_plans.TryGetValue(region, out var sites))
                    _plans.Add(region, sites = BarrierSites.Pick(bundle));
                foreach (var site in sites)
                {
                    if (!streamer.IsLoaded(site.Fragment)) continue;
                    _present.Add(site.Id);
                    if (_gates.ContainsKey(site.Id) || _supports.ContainsKey(site.Id)) continue;
                    var rotation = Quaternion.LookRotation(MazeDirections.ToVector3(site.Direction));
                    if (site.Collapse)
                    {
                        var support = Instantiate(_collapse, site.Position(region), rotation).AddComponent<BarrierCollapse>();
                        support.Setup(_kit, _fallen.Contains(site.Id));
                        _supports.Add(site.Id, support);
                        continue;
                    }
                    var gate = Instantiate(_gate, site.Position(region), rotation).AddComponent<PassageGate>();
                    if (!_states.TryGetValue(site.Id, out var state)) state = new GateState();
                    gate.Setup(state, _kit);
                    _gates.Add(site.Id, gate);
                }
            }

            _stale.Clear();
            foreach (var region in _plans.Keys)
                if (!_loaded.Contains(region)) _stale.Add(region);
            foreach (var region in _stale) _plans.Remove(region);
            _removed.Clear();
            foreach (var pair in _gates)
                if (!_present.Contains(pair.Key)) _removed.Add(pair.Key);
            foreach (var pair in _supports)
                if (!_present.Contains(pair.Key)) _removed.Add(pair.Key);
            foreach (long id in _removed)
            {
                if (_supports.TryGetValue(id, out var support))
                {
                    Destroy(support.gameObject);
                    _supports.Remove(id);
                    continue;
                }
                Destroy(_gates[id].gameObject);
                _gates.Remove(id);
            }
        }

        private void LateUpdate()
        {
            _prompt = null;
            _progress = 0;
            var world = MazeWorld.Instance;
            if (!world || world.Streamer == null || !_player || !_kit || !_gate) return;
            if (_dirty) Sync(world.Streamer);
            bool control = _player.ControlEnabled && !_player.Health.IsDead && Time.timeScale > 0;
            var eye = _player.Camera.transform;
            if (_pistol != PistolController.Instance)
            {
                if (_pistol) _pistol.Fired -= OnShot;
                _pistol = PistolController.Instance;
                if (_pistol) _pistol.Fired += OnShot;
            }
            if (control && _supports.Count > 0 && Physics.Raycast(eye.position, eye.forward, out var hit,
                2.8f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                TrySupport(hit.collider, InteractKey.WasPressed, true);

            foreach (var pair in _gates)
            {
                var gate = pair.Value;
                var local = gate.transform.InverseTransformPoint(eye.position);
                bool focus = control && Faces(gate.transform, eye, local);
                if (focus)
                {
                    _prompt = gate.Prompt(local.z);
                    if (_prompt != null && InteractKey.WasPressed && gate.Close(local.z))
                    {
                        _states[pair.Key] = gate.State;
                        if (!_announced) Announcements.Post("Brama się zatrzasnęła");
                        _announced = true;
                    }
                    _progress = gate.Progress;
                }
                gate.Advance(Time.deltaTime, local.z, focus && InteractKey.IsPressed);
                if (!gate.State.Closed) _states.Remove(pair.Key);
            }
        }

        private void OnShot(ShotResult shot)
        {
            if (shot.HitSomething) TrySupport(shot.Collider, true, false);
        }

        private void TrySupport(Collider hit, bool strike, bool showPrompt)
        {
            foreach (var pair in _supports)
            {
                var support = pair.Value;
                if (!support.IsSupport(hit)) continue;
                if (showPrompt) _prompt = "[E]  Wybij podporę";
                if (strike && support.Strike()) _fallen.Add(pair.Key);
                return;
            }
        }

        // Target the open passage without a trigger that would intercept other interactions.
        private static bool Faces(Transform gate, Transform eye, Vector3 local)
        {
            if (Mathf.Abs(local.z) > 2.8f || Mathf.Abs(local.x) > 2.3f) return false;
            Vector3 direction = gate.InverseTransformDirection(eye.forward);
            if (Mathf.Abs(direction.z) < .35f) return false;
            float distance = -local.z / direction.z;
            Vector3 point = local + direction * distance;
            return distance > 0 && distance < 2.8f && Mathf.Abs(point.x) <= 2 && point.y > 0 && point.y < 4
                && (!Physics.Raycast(eye.position, eye.forward, out var hit, distance, GameLayers.WorldMask,
                    QueryTriggerInteraction.Ignore) || hit.transform == gate);
        }
    }
}
