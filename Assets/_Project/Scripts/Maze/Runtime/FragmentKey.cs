using System;
using UnityEngine;

namespace LabyrinthOfEndless.Maze.Runtime
{
    /// <summary>Names one fragment of the endless world: the region and the fragment inside it.</summary>
    public readonly struct FragmentKey : IEquatable<FragmentKey>
    {
        public FragmentKey(Vector2Int region, Vector2Int fragment)
        {
            Region = region;
            Fragment = fragment;
        }

        /// <summary>Coordinates of the region; see <c>WorldLayout</c>.</summary>
        public Vector2Int Region { get; }

        /// <summary>Fragment coordinates inside the region.</summary>
        public Vector2Int Fragment { get; }

        public bool Equals(FragmentKey other)
        {
            return Region == other.Region && Fragment == other.Fragment;
        }

        public override bool Equals(object obj)
        {
            return obj is FragmentKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Region.x * 73856093;
                hash ^= Region.y * 19349663;
                hash ^= Fragment.x * 83492791;
                hash ^= Fragment.y * 50331653;
                return hash;
            }
        }

        public override string ToString()
        {
            return $"{Region.x},{Region.y}:{Fragment.x},{Fragment.y}";
        }
    }
}
