using System;
using UnityEngine;

namespace LabyrinthOfEndless.Vignettes
{
    /// <summary>One attempt at a world and the farthest gate it walked through.</summary>
    [Serializable]
    public sealed class GateAttempt
    {
        [SerializeField] private int _seed;
        [SerializeField] private long _id;
        [SerializeField] private Vector2Int _from;
        [SerializeField] private Vector2Int _to;
        [SerializeField] private int _depth;

        private GateAttempt()
        {
        }

        public GateAttempt(int seed, long id, Vector2Int from, Vector2Int to, int depth)
        {
            _seed = seed;
            _id = id;
            _from = from;
            _to = to;
            _depth = depth;
        }

        public int Seed => _seed;

        public long Id => _id;

        /// <summary>The region before the gate.</summary>
        public Vector2Int From => _from;

        /// <summary>The region the gate leads into.</summary>
        public Vector2Int To => _to;

        /// <summary>Gates toward the Beacon behind the attempt once it was through.</summary>
        public int Depth => _depth;

        public void Reach(Vector2Int from, Vector2Int to, int depth)
        {
            _from = from;
            _to = to;
            _depth = depth;
        }
    }
}
