using System.Collections.Generic;
using LabyrinthOfEndless.Core;
using LabyrinthOfEndless.Maze.Decoration;
using LabyrinthOfEndless.Maze.Runtime;
using UnityEngine;
using Key = System.ValueTuple<bool, long>;

namespace LabyrinthOfEndless.Items
{
    public sealed class LootField : MonoBehaviour
    {
        private readonly Dictionary<Key, Pickup> _active = new();
        private readonly HashSet<Key> _taken = new();
        private readonly HashSet<Key> _wanted = new();
        private readonly List<Key> _removed = new();
        private readonly Stack<Pickup>[] _pools = NewPools();
        private bool _dirty = true;
        private float _retry;

        private void OnEnable()
        {
            WorldEvents.AreaChanged += Refresh;
            WorldProps.Changed += Refresh;
            WorldEvents.OriginShifted += Shift;
            WorldChanges.Register(WorldChangeKind.LootTaken, ApplyTaken, HandleTake, CollectTaken);
            Refresh();
        }

        private void OnDisable()
        {
            WorldEvents.AreaChanged -= Refresh;
            WorldProps.Changed -= Refresh;
            WorldEvents.OriginShifted -= Shift;
            WorldChanges.Unregister(WorldChangeKind.LootTaken, ApplyTaken);
        }

        // ---- Co-op (docs/multiplayer.md): loot is shared, the host decides who took it ----

        /// <summary>The change that says the place under <paramref name="key"/> was emptied. Value 1 marks a crate.</summary>
        public static WorldChange TakenChange(bool crate, long id, int player = 0)
        {
            return new WorldChange(WorldChangeKind.LootTaken, id, crate ? 1 : 0, player: player);
        }

        /// <summary>Whether the place is already emptied in this run.</summary>
        public bool IsTaken(bool crate, long id) => _taken.Contains((crate, id));

        private void ApplyTaken(WorldChange change)
        {
            MarkTaken((change.Value == 1, change.Id));
        }

        private bool HandleTake(WorldChange request)
        {
            Key key = (request.Value == 1, request.Id);
            if (_taken.Contains(key))
            {
                return false;
            }

            MarkTaken(key);
            WorldChanges.Report(request);
            return true;
        }

        private void CollectTaken(List<WorldChange> into)
        {
            foreach (Key key in _taken)
            {
                into.Add(TakenChange(key.Item1, key.Item2));
            }
        }

        private void MarkTaken(Key key)
        {
            _taken.Add(key);
            if (_active.ContainsKey(key))
            {
                Release(key);
            }
        }

        private void Refresh() => _dirty = true;

        private void Shift(Vector3 offset)
        {
            foreach (var item in _active.Values) item.transform.position += offset;
            Refresh();
        }

        // Coalesce notifications: props can publish during a shift, before the new origin is live.
        private void LateUpdate()
        {
            if (!_dirty && Time.time < _retry) return;
            var world = WorldEvents.Current;
            if (world == null) return;
            _dirty = false;
            _retry = float.PositiveInfinity;
            Sync(world.Seed, world.LootSpots, WorldProps.Crates, WorldOrigin.Offset);
        }

        public static long CrateId(Vector3 position, Vector3 origin)
        {
            // One pickup per stack. Quantize after adding the origin in double precision.
            int x = (int)System.Math.Round(((double)position.x + origin.x) * 10);
            int z = (int)System.Math.Round(((double)position.z + origin.z) * 10);
            return ((long)x << 32) | (uint)z;
        }

        public void Sync(int seed, IReadOnlyList<WorldSpot> spots, IReadOnlyList<Vector3> crates, Vector3 origin)
        {
            _wanted.Clear();
            for (int i = 0; i < spots.Count; i++)
            {
                var spot = spots[i];
                Ensure((false, spot.Id), spot.Position, seed);
            }

            for (int i = 0; i < crates.Count; i++)
            {
                var crate = crates[i];
                if (crate.y > .1f) continue;
                var key = (true, CrateId(crate, origin));
                if (_taken.Contains(key)) continue;
                if (Physics.Raycast(crate + Vector3.up * 1.1f, Vector3.down, out var hit, 1.1f,
                    GameLayers.PropMask, QueryTriggerInteraction.Ignore))
                    Ensure(key, hit.point, seed);
                else
                    _retry = Time.time + .5f;
            }

            _removed.Clear();
            foreach (var key in _active.Keys)
                if (!_wanted.Contains(key)) _removed.Add(key);
            foreach (var key in _removed) Release(key);
        }

        private void Ensure(Key key, Vector3 position, int seed)
        {
            if (_taken.Contains(key) || !_wanted.Add(key)) return;
            if (!_active.TryGetValue(key, out var item))
            {
                uint hash = (uint)(key.Item2 ^ (key.Item2 >> 32) ^ seed);
                hash = unchecked((hash ^ (hash >> 16)) * 0x9E3779B9u);
                var kind = LootTable.Pick(hash);
                var pool = _pools[(int)kind];
                item = pool.Count > 0 ? pool.Pop() : Pickup.Create(transform, kind);
                item.Key = key;
                item.transform.rotation = Quaternion.Euler(0, hash % 180, 0);
                _active.Add(key, item);
            }
            item.transform.position = position;
            item.gameObject.SetActive(true);
        }

        public void Collect(Pickup item)
        {
            Key key = item.Key;
            _taken.Add(key);
            Release(key);

            // Solo and host: tell the others. Client: ask the host, which confirms to everyone.
            WorldChange change = TakenChange(key.Item1, key.Item2, WorldPlayers.Local?.PlayerId ?? 0);
            if (WorldChanges.Submit(change))
            {
                WorldChanges.Report(change);
            }
        }

        public void CopyTaken(List<long> spots, List<long> crates)
        {
            spots.Clear();
            crates.Clear();
            foreach (Key key in _taken)
            {
                if (key.Item1)
                {
                    crates.Add(key.Item2);
                }
                else
                {
                    spots.Add(key.Item2);
                }
            }
        }

        public void Remember(IReadOnlyList<long> spots, IReadOnlyList<long> crates)
        {
            for (int i = 0; i < spots.Count; i++)
            {
                _taken.Add((false, spots[i]));
            }

            for (int i = 0; i < crates.Count; i++)
            {
                _taken.Add((true, crates[i]));
            }

            _dirty = true;
        }

        private static Stack<Pickup>[] NewPools()
        {
            var pools = new Stack<Pickup>[LootTable.KindCount];
            for (int i = 0; i < pools.Length; i++) pools[i] = new Stack<Pickup>();
            return pools;
        }

        private void Release(Key key)
        {
            var item = _active[key];
            _active.Remove(key);
            item.gameObject.SetActive(false);
            _pools[(int)item.Kind].Push(item);
        }
    }
}
