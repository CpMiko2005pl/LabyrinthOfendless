using UnityEngine;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>
    /// A place where a flock of ravens can sit, planned from the generated region
    /// (<see cref="RavenPerches"/>). Positions are in region space; the scene position is
    /// <c>region.RegionToWorld(position)</c>, which follows origin shifts by itself.
    /// <see cref="Id"/> uses the layout of <c>Core.WorldSpot.Id</c> with kind
    /// <see cref="RavenPerches.SpotKind"/>, so it is stable for a world seed.
    /// </summary>
    public sealed class RavenPerch
    {
        public RavenPerch(long id, Vector2Int region, RavenPerchKind kind, Vector3 position, Vector3 along, Vector3 lookOut,
            float halfLength, float lure, uint seed)
        {
            Id = id;
            Region = region;
            Kind = kind;
            Position = position;
            Along = along;
            LookOut = lookOut;
            HalfLength = halfLength;
            Lure = lure;
            Seed = seed;
        }

        public long Id { get; }

        public Vector2Int Region { get; }

        public RavenPerchKind Kind { get; }

        /// <summary>
        /// Region space. A wall top: the middle of the line the birds sit on, at the height of the
        /// wall. A tower: the middle of its crown walk. A tree: the trunk's foot.
        /// </summary>
        public Vector3 Position { get; }

        /// <summary>Horizontal unit vector along which the birds of a wall or tower perch spread.</summary>
        public Vector3 Along { get; }

        /// <summary>Horizontal unit vector the birds mostly face: out over the corridor they watch.</summary>
        public Vector3 LookOut { get; }

        /// <summary>How far from <see cref="Position"/> along <see cref="Along"/> the birds may sit, metres.</summary>
        public float HalfLength { get; }

        /// <summary>How much the ravens like it: higher near enemies and loot, and on trees.</summary>
        public float Lure { get; }

        public uint Seed { get; }

        /// <summary>Birds of the flock that starts here; 0 for a perch that waits empty for a flock to land.</summary>
        public int FlockSize { get; internal set; }

        /// <summary>Height of the seats above the ground under them, metres (for a tree, of its crown).</summary>
        public float Height { get; internal set; }

        /// <summary>A tree perch: the tree's seed, height, squeeze, lean and turn, to find its branches.</summary>
        public TreeShape Tree { get; internal set; }

        /// <summary>A tree perch's seats on its branches once found (region space), or null.</summary>
        public Vector3[] TreeSeats { get; internal set; }

        /// <summary>Where the birds of this perch are seen from far: the middle of the seats, region space.</summary>
        public Vector3 Centre => Kind == RavenPerchKind.Tree ? Position + Vector3.up * Height : Position;

        public readonly struct TreeShape
        {
            public TreeShape(uint seed, float height, float squeeze, float lean, Quaternion rotation, bool great)
            {
                Seed = seed;
                TreeHeight = height;
                Squeeze = squeeze;
                Lean = lean;
                Rotation = rotation;
                Great = great;
            }

            public uint Seed { get; }
            public float TreeHeight { get; }
            public float Squeeze { get; }
            public float Lean { get; }
            public Quaternion Rotation { get; }

            /// <summary>A great tree (a landmark) rather than a dressing prop.</summary>
            public bool Great { get; }
        }
    }
}
