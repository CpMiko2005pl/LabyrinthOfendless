using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Enemies
{
    public sealed class LostPopulation
    {
        private readonly HashSet<long> _occupied = new();
        private readonly HashSet<long> _killed = new();

        public static int Target(int baseline, int depth) =>
            baseline <= 0 ? 0 : Mathf.Min(8, baseline + Mathf.Clamp(depth, 0, 4));

        public static float Strength(int depth) => 1f + Mathf.Clamp(depth, 0, 8) * 0.03f;

        public bool TryReserve(long id) => !_killed.Contains(id) && _occupied.Add(id);
        public void Release(long id) => _occupied.Remove(id);
        public void Kill(long id) => _killed.Add(id);

        public void Clear()
        {
            _occupied.Clear();
            _killed.Clear();
        }
    }
}
