using System.Collections.Generic;
using UnityEngine;

namespace LabyrinthOfEndless.Footprints
{
    /// <summary>
    /// Every footprint lying in the ash, whoever made it, oldest first, at most
    /// <see cref="Capacity"/> at once — the pooled store of the mechanic, built like the
    /// blood trail (<c>Combat.BloodTrail</c>) but shared by all walkers. Prints of
    /// different walkers interleave in laying order; each carries its owner and a segment
    /// number, and <see cref="TryWalk"/> follows one owner's prints within one segment,
    /// stepping over everyone else's. A segment ends where its walker left the ash,
    /// teleported or trod too softly to print, so a follower stops there instead of
    /// jumping the gap. Every print wears at the same pace and is gone after
    /// <see cref="FootprintRules.Lifetime"/>; a gust (<see cref="Wipe"/>) or the Shift
    /// (<see cref="RemoveRegions"/>) takes prints at once. Plain C#, fixed arrays, no
    /// allocations after it is made.
    /// </summary>
    public sealed class FootprintTrail
    {
        /// <summary>Hard cap on prints lying at once; the oldest gives way first.</summary>
        public const int Capacity = 512;

        private Vector3[] _positions = new Vector3[Capacity];
        private Vector3[] _normals = new Vector3[Capacity];
        private Vector2[] _headings = new Vector2[Capacity];
        private float[] _wear = new float[Capacity];
        private float[] _depths = new float[Capacity];
        private int[] _owners = new int[Capacity];
        private int[] _segments = new int[Capacity];
        private byte[] _walkers = new byte[Capacity];
        private byte[] _looks = new byte[Capacity];
        private Vector2Int[] _regions = new Vector2Int[Capacity];

        // Scratch twins for RemoveRegions compaction, made once.
        private Vector3[] _scratchPositions = new Vector3[Capacity];
        private Vector3[] _scratchNormals = new Vector3[Capacity];
        private Vector2[] _scratchHeadings = new Vector2[Capacity];
        private float[] _scratchWear = new float[Capacity];
        private float[] _scratchDepths = new float[Capacity];
        private int[] _scratchOwners = new int[Capacity];
        private int[] _scratchSegments = new int[Capacity];
        private byte[] _scratchWalkers = new byte[Capacity];
        private byte[] _scratchLooks = new byte[Capacity];
        private Vector2Int[] _scratchRegions = new Vector2Int[Capacity];

        private int _head;

        /// <summary>Prints lying now.</summary>
        public int Count { get; private set; }

        /// <summary>The sequence number of the oldest print lying; print numbers only grow.</summary>
        public int FirstSequence { get; private set; }

        /// <summary>The sequence number the next print will get.</summary>
        public int NextSequence => FirstSequence + Count;

        /// <summary>Grows whenever a print is laid, fades away or moves, so a view knows to rebuild.</summary>
        public int Version { get; private set; }

        /// <summary>The atlas tile of a print: boot and bare down the rows, left and right across.</summary>
        public static int LookOf(FootprintKind kind, FootSide side) => (int)kind * 2 + (int)side;

        /// <summary>Lays a print. When the trail is full the oldest print gives way.</summary>
        public void Add(Vector3 position, Vector3 normal, Vector2 heading, float depth, int owner, int segment,
            FootprintWalker walker, FootprintKind kind, FootSide side, Vector2Int region)
        {
            if (Count == Capacity)
            {
                RemoveOldest();
            }

            int slot = Slot(Count);
            _positions[slot] = position;
            _normals[slot] = normal;
            _headings[slot] = heading;
            _depths[slot] = Mathf.Clamp01(depth);
            _owners[slot] = owner;
            _segments[slot] = segment;
            _walkers[slot] = (byte)walker;
            _looks[slot] = (byte)LookOf(kind, side);
            _regions[slot] = region;
            _wear[slot] = 0f;
            Count++;
            Version++;
        }

        /// <summary>Wears every print by <paramref name="deltaTime"/>; gone at <see cref="FootprintRules.Lifetime"/>.</summary>
        public void Tick(float deltaTime)
        {
            if (Count == 0 || deltaTime <= 0f)
            {
                return;
            }

            float wear = deltaTime / FootprintRules.Lifetime;
            for (int i = 0; i < Count; i++)
            {
                _wear[Slot(i)] += wear;
            }

            while (Count > 0 && _wear[_head] >= 1f)
            {
                RemoveOldest();
            }
        }

        /// <summary>The world has re-centred itself: every print moves by the same offset.</summary>
        public void Shift(Vector3 offset)
        {
            for (int i = 0; i < Count; i++)
            {
                _positions[Slot(i)] += offset;
            }

            if (Count > 0)
            {
                Version++;
            }
        }

        /// <summary>
        /// A falling-ash gust (or a new attempt): every print is buried at once. Sequence
        /// numbers keep growing, so a follower holding an old number loses its trail
        /// cleanly instead of landing on a new print.
        /// </summary>
        public void Wipe()
        {
            FirstSequence += Count;
            Count = 0;
            _head = 0;
            Version++;
        }

        /// <summary>
        /// Takes away the prints of the given regions (the Shift rebuilt them, so their
        /// floors are new). Prints elsewhere keep their order and their numbers: the
        /// sequence numbers of the survivors do not move. Returns how many went.
        /// </summary>
        public int RemoveRegions(IReadOnlyList<Vector2Int> regions)
        {
            if (Count == 0 || regions == null || regions.Count == 0)
            {
                return 0;
            }

            // Compaction renumbers the survivors from FirstSequence. Only prints in
            // far, unbuilt regions go, and the tracker re-checks its cursor against
            // where it last stood, so a moved number loses the trail instead of
            // following a wrong print.
            int kept = 0;
            for (int i = 0; i < Count; i++)
            {
                int slot = Slot(i);
                if (ContainsRegion(regions, _regions[slot]))
                {
                    continue;
                }

                _scratchPositions[kept] = _positions[slot];
                _scratchNormals[kept] = _normals[slot];
                _scratchHeadings[kept] = _headings[slot];
                _scratchWear[kept] = _wear[slot];
                _scratchDepths[kept] = _depths[slot];
                _scratchOwners[kept] = _owners[slot];
                _scratchSegments[kept] = _segments[slot];
                _scratchWalkers[kept] = _walkers[slot];
                _scratchLooks[kept] = _looks[slot];
                _scratchRegions[kept] = _regions[slot];
                kept++;
            }

            int removed = Count - kept;
            if (removed == 0)
            {
                return 0;
            }

            Swap(ref _positions, ref _scratchPositions);
            Swap(ref _normals, ref _scratchNormals);
            Swap(ref _headings, ref _scratchHeadings);
            Swap(ref _wear, ref _scratchWear);
            Swap(ref _depths, ref _scratchDepths);
            Swap(ref _owners, ref _scratchOwners);
            Swap(ref _segments, ref _scratchSegments);
            Swap(ref _walkers, ref _scratchWalkers);
            Swap(ref _looks, ref _scratchLooks);
            Swap(ref _regions, ref _scratchRegions);
            Count = kept;
            _head = 0;
            Version++;
            return removed;
        }

        public bool Contains(int sequence) => sequence >= FirstSequence && sequence < NextSequence;

        public Vector3 PositionOf(int sequence) => _positions[SlotOf(sequence)];

        public Vector3 NormalOf(int sequence) => _normals[SlotOf(sequence)];

        /// <summary>Where the walker was heading, a ground-plane unit vector (x, z as y).</summary>
        public Vector2 HeadingOf(int sequence) => _headings[SlotOf(sequence)];

        public float DepthOf(int sequence) => _depths[SlotOf(sequence)];

        public int OwnerOf(int sequence) => _owners[SlotOf(sequence)];

        public int SegmentOf(int sequence) => _segments[SlotOf(sequence)];

        public FootprintWalker WalkerOf(int sequence) => (FootprintWalker)_walkers[SlotOf(sequence)];

        public int LookOf(int sequence) => _looks[SlotOf(sequence)];

        public Vector2Int RegionOf(int sequence) => _regions[SlotOf(sequence)];

        /// <summary>How worn the print is, 0 fresh to 1 gone. Age is wear times the lifetime.</summary>
        public float WearOf(int sequence) => _wear[SlotOf(sequence)];

        /// <summary>
        /// The freshest print of one walker kind within <paramref name="radius"/> of
        /// <paramref name="from"/> and no older than <paramref name="maxWear"/>, measured
        /// on the ground plane and up to 2 m apart in height. The freshest leads toward
        /// the walker.
        /// </summary>
        public bool TryFindFreshestNear(Vector3 from, float radius, FootprintWalker walker, float maxWear, out int sequence)
        {
            float radiusSquared = radius * radius;
            for (int i = Count - 1; i >= 0; i--)
            {
                int slot = Slot(i);
                if (_walkers[slot] != (byte)walker || _wear[slot] > maxWear)
                {
                    continue;
                }

                Vector3 offset = _positions[slot] - from;
                if (Mathf.Abs(offset.y) <= 2f && offset.x * offset.x + offset.z * offset.z <= radiusSquared)
                {
                    sequence = FirstSequence + i;
                    return true;
                }
            }

            sequence = -1;
            return false;
        }

        /// <summary>
        /// Moves <paramref name="sequence"/> forward along its owner's prints in the same
        /// segment, print by print (other walkers' prints in between are stepped over),
        /// until the walk covers <paramref name="stride"/> metres, the segment ends, or
        /// the next print has worn past <paramref name="maxWear"/>. False when the print
        /// is gone, belongs to another owner or segment than the walk expects, or is
        /// already the last trusted one: the trail ends there.
        /// </summary>
        public bool TryWalk(ref int sequence, float stride, float maxWear, out Vector3 point)
        {
            point = default;
            if (!Contains(sequence) || WearOf(sequence) > maxWear)
            {
                return false;
            }

            int owner = OwnerOf(sequence);
            int segment = SegmentOf(sequence);
            int current = sequence;
            float walked = 0f;
            while (walked < stride)
            {
                int next = NextOfOwner(current, owner, segment);
                if (next < 0 || WearOf(next) > maxWear)
                {
                    break;
                }

                walked += Vector3.Distance(PositionOf(current), PositionOf(next));
                current = next;
            }

            point = PositionOf(current);
            if (current == sequence)
            {
                return false;
            }

            sequence = current;
            return true;
        }

        private int NextOfOwner(int sequence, int owner, int segment)
        {
            for (int candidate = sequence + 1; candidate < NextSequence; candidate++)
            {
                int slot = SlotOf(candidate);
                if (_owners[slot] == owner)
                {
                    return _segments[slot] == segment ? candidate : -1;
                }
            }

            return -1;
        }

        private static bool ContainsRegion(IReadOnlyList<Vector2Int> regions, Vector2Int region)
        {
            for (int i = 0; i < regions.Count; i++)
            {
                if (regions[i] == region)
                {
                    return true;
                }
            }

            return false;
        }

        private static void Swap<T>(ref T[] a, ref T[] b)
        {
            T[] hold = a;
            a = b;
            b = hold;
        }

        private void RemoveOldest()
        {
            _head = (_head + 1) % Capacity;
            Count--;
            FirstSequence++;
            Version++;
        }

        private int Slot(int index) => (_head + index) % Capacity;

        private int SlotOf(int sequence) => Slot(sequence - FirstSequence);
    }
}
