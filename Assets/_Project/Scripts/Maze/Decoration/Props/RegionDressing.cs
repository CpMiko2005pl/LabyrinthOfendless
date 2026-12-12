using System.Collections.Generic;
using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Decoration.Props
{
    /// <summary>
    /// The planned dressing of a whole region: every prop and every pool of water, sorted
    /// into the fragments that will build them. Pure data, made by <see cref="ChamberDresser"/>.
    /// </summary>
    public sealed class RegionDressing
    {
        private readonly List<PropPlacement> _props;
        private readonly List<WaterPool> _pools;
        private readonly List<int>[] _byFragment;
        private readonly List<int>[] _poolsByFragment;

        internal RegionDressing(RegionData region, List<PropPlacement> props, List<WaterPool> pools)
        {
            Region = region;
            _props = props;
            _pools = pools;

            int fragments = region.FragmentsX * region.FragmentsY;
            _byFragment = new List<int>[fragments];
            _poolsByFragment = new List<int>[fragments];
            for (int i = 0; i < fragments; i++)
            {
                _byFragment[i] = new List<int>();
                _poolsByFragment[i] = new List<int>();
            }

            for (int i = 0; i < props.Count; i++)
            {
                _byFragment[FragmentIndex(props[i].Position.x, props[i].Position.z)].Add(i);
            }

            for (int i = 0; i < pools.Count; i++)
            {
                Vector2 centre = pools[i].Center;
                _poolsByFragment[FragmentIndex(centre.x, centre.y)].Add(i);
            }
        }

        public RegionData Region { get; }

        public IReadOnlyList<PropPlacement> Props => _props;

        public IReadOnlyList<WaterPool> Pools => _pools;

        /// <summary>Indices into <see cref="Props"/> of the props a fragment builds.</summary>
        public IReadOnlyList<int> GetFragmentProps(int fragmentX, int fragmentY)
        {
            return _byFragment[fragmentY * Region.FragmentsX + fragmentX];
        }

        /// <summary>Indices into <see cref="Pools"/> of the pools a fragment builds (by the pool's centre).</summary>
        public IReadOnlyList<int> GetFragmentPools(int fragmentX, int fragmentY)
        {
            return _poolsByFragment[fragmentY * Region.FragmentsX + fragmentX];
        }

        /// <summary>The fragment that builds a prop standing at a region position.</summary>
        public Vector2Int FragmentOf(float x, float z)
        {
            int fx = Mathf.Clamp(Mathf.FloorToInt(x / MazeMetrics.FragmentSize), 0, Region.FragmentsX - 1);
            int fz = Mathf.Clamp(Mathf.FloorToInt(z / MazeMetrics.FragmentSize), 0, Region.FragmentsY - 1);
            return new Vector2Int(fx, fz);
        }

        public int Count(PropKind kind)
        {
            int count = 0;
            for (int i = 0; i < _props.Count; i++)
            {
                if (_props[i].Kind == kind)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>Hash of every placement; equal plans have equal checksums.</summary>
        public ulong ComputeChecksum()
        {
            ulong hash = 14695981039346656037UL;
            for (int i = 0; i < _props.Count; i++)
            {
                PropPlacement p = _props[i];
                hash = Mix(hash, (uint)p.Kind | ((uint)p.Chamber << 8) | (p.Solid ? 1u << 30 : 0u) | (p.Lit ? 1u << 31 : 0u));
                hash = Mix(hash, Quantise(p.Position.x));
                hash = Mix(hash, Quantise(p.Position.y));
                hash = Mix(hash, Quantise(p.Position.z));
                hash = Mix(hash, Quantise(p.Rotation.x) ^ (Quantise(p.Rotation.y) << 16));
                hash = Mix(hash, Quantise(p.Rotation.z) ^ (Quantise(p.Rotation.w) << 16));
                hash = Mix(hash, Quantise(p.Size.x) ^ (Quantise(p.Size.y) << 10) ^ (Quantise(p.Size.z) << 20));
                hash = Mix(hash, p.Seed);
            }

            for (int i = 0; i < _pools.Count; i++)
            {
                WaterPool pool = _pools[i];
                hash = Mix(hash, (uint)pool.Chamber);
                hash = Mix(hash, Quantise(pool.Min.x) ^ (Quantise(pool.Min.y) << 16));
                hash = Mix(hash, Quantise(pool.Max.x) ^ (Quantise(pool.Max.y) << 16));
                hash = Mix(hash, (uint)pool.Seed);
            }

            return hash;
        }

        private int FragmentIndex(float x, float z)
        {
            Vector2Int fragment = FragmentOf(x, z);
            return fragment.y * Region.FragmentsX + fragment.x;
        }

        private static uint Quantise(float value)
        {
            return unchecked((uint)Mathf.RoundToInt(value * 1000f));
        }

        private static ulong Mix(ulong hash, uint value)
        {
            unchecked
            {
                hash ^= value;
                hash *= 1099511628211UL;
                return hash;
            }
        }
    }
}
