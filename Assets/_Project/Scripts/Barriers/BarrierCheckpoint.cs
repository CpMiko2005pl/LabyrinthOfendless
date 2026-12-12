using System;
using System.Collections.Generic;
using System.IO;
using LabyrinthOfEndless.Save;
using UnityEngine;

namespace LabyrinthOfEndless.Barriers
{
    [Serializable]
    public sealed class BarrierCheckpoint
    {
        [SerializeField] private int _seed;
        [SerializeField] private long _ticks;
        [SerializeField] private List<long> _fallen = new();
        [SerializeField] private List<long> _closed = new();
        [SerializeField] private List<int> _sides = new();

        private static string PathName => Path.Combine(Application.persistentDataPath, "barriers.json");

        public static BarrierCheckpoint Capture(int seed, long ticks, HashSet<long> fallen, Dictionary<long, GateState> gates)
        {
            var data = new BarrierCheckpoint { _seed = seed, _ticks = ticks };
            data._fallen.AddRange(fallen);
            foreach (var pair in gates)
            {
                if (!pair.Value.Closed) continue;
                data._closed.Add(pair.Key);
                data._sides.Add(pair.Value.CanLift(1) ? 1 : -1);
            }
            return data;
        }

        public bool Apply(int seed, long ticks, HashSet<long> fallen, Dictionary<long, GateState> gates)
        {
            if (_seed != seed || _ticks != ticks || _fallen == null || _closed == null ||
                _sides == null || _closed.Count != _sides.Count) return false;
            fallen.UnionWith(_fallen);
            for (int i = 0; i < _closed.Count; i++)
            {
                var gate = new GateState();
                if (gate.Close(_sides[i])) gates[_closed[i]] = gate;
            }
            return true;
        }

        public static void Write(int seed, HashSet<long> fallen, Dictionary<long, GateState> gates)
        {
            try
            {
                var data = Capture(seed, File.GetLastWriteTimeUtc(GameSaveFile.DefaultPath).Ticks, fallen, gates);
                File.WriteAllText(PathName, JsonUtility.ToJson(data));
            }
            catch (Exception e) when (FileError(e)) { Debug.LogWarning("[Barriers] " + e.Message); }
        }

        public static void Read(int seed, HashSet<long> fallen, Dictionary<long, GateState> gates)
        {
            try
            {
                if (!File.Exists(PathName)) return;
                var data = JsonUtility.FromJson<BarrierCheckpoint>(File.ReadAllText(PathName));
                data?.Apply(seed, File.GetLastWriteTimeUtc(GameSaveFile.DefaultPath).Ticks, fallen, gates);
            }
            catch (Exception e) when (FileError(e)) { Debug.LogWarning("[Barriers] " + e.Message); }
        }

        private static bool FileError(Exception e) => e is IOException or UnauthorizedAccessException or ArgumentException;
    }
}
