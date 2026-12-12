using UnityEngine;

namespace LabyrinthOfEndless.Combat
{
    /// <summary>
    /// The drops of blood a wounded player leaves behind (DESIGN.md 4.3), oldest first, at most
    /// <see cref="Capacity"/> at once. Every drop dries at the same pace, faster in rain, so the
    /// oldest always goes first and the drops stay in one unbroken run. A bandage or deep water
    /// breaks the trail: drops laid after a break belong to a new segment, and a tracker that
    /// follows the trail stops at the end of its segment. Plain C#, no allocations after it is
    /// made.
    /// </summary>
    public sealed class BloodTrail
    {
        public const int Capacity = 60;

        /// <summary>Seconds a drop lasts in dry weather.</summary>
        public const float DryLifetime = 240f;

        /// <summary>How many times faster drops wash away in the heaviest rain.</summary>
        public const float RainWear = 4f;

        private readonly Vector3[] _positions = new Vector3[Capacity];
        private readonly Vector3[] _normals = new Vector3[Capacity];
        private readonly float[] _wear = new float[Capacity];
        private readonly float[] _sizes = new float[Capacity];
        private readonly int[] _segments = new int[Capacity];
        private readonly int[] _looks = new int[Capacity];

        private int _head;
        private int _segment;
        private bool _broken;

        /// <summary>Drops lying now.</summary>
        public int Count { get; private set; }

        /// <summary>The sequence number of the oldest drop lying; drop numbers only grow.</summary>
        public int FirstSequence { get; private set; }

        /// <summary>The sequence number the next drop will get.</summary>
        public int NextSequence => FirstSequence + Count;

        /// <summary>Grows whenever a drop is laid, dries away or moves, so a view knows to rebuild.</summary>
        public int Version { get; private set; }

        /// <summary>Lays a drop. When the trail is full the oldest drop gives way.</summary>
        /// <param name="look">Which picture of a drop to show; the trail only keeps it.</param>
        public void Add(Vector3 position, Vector3 normal, float size, int look)
        {
            if (Count == Capacity)
            {
                RemoveOldest();
            }

            if (_broken)
            {
                _broken = false;
                _segment++;
            }

            int slot = Slot(Count);
            _positions[slot] = position;
            _normals[slot] = normal;
            _sizes[slot] = size;
            _segments[slot] = _segment;
            _looks[slot] = look;
            _wear[slot] = 0f;
            Count++;
            Version++;
        }

        /// <summary>Ends the current segment: the next drop starts a new one (bandage, deep water).</summary>
        public void Break()
        {
            _broken = true;
        }

        /// <summary>Dries every drop by <paramref name="deltaTime"/>; rain (0–1) washes them away faster.</summary>
        public void Tick(float deltaTime, float rain)
        {
            if (Count == 0 || deltaTime <= 0f)
            {
                return;
            }

            float wear = deltaTime * (1f + RainWear * Mathf.Clamp01(rain)) / DryLifetime;
            for (int i = 0; i < Count; i++)
            {
                _wear[Slot(i)] += wear;
            }

            while (Count > 0 && _wear[_head] >= 1f)
            {
                RemoveOldest();
            }
        }

        /// <summary>The world has re-centred itself: every drop moves by the same offset.</summary>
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

        /// <summary>Removes every drop, for a new run.</summary>
        public void Clear()
        {
            FirstSequence += Count;
            Count = 0;
            _head = 0;
            _broken = false;
            _segment++;
            Version++;
        }

        public bool Contains(int sequence) => sequence >= FirstSequence && sequence < NextSequence;

        public Vector3 PositionOf(int sequence) => _positions[SlotOf(sequence)];

        public Vector3 NormalOf(int sequence) => _normals[SlotOf(sequence)];

        public float SizeOf(int sequence) => _sizes[SlotOf(sequence)];

        public int SegmentOf(int sequence) => _segments[SlotOf(sequence)];

        public int LookOf(int sequence) => _looks[SlotOf(sequence)];

        /// <summary>How dry the drop is, 0 fresh to 1 gone.</summary>
        public float WearOf(int sequence) => _wear[SlotOf(sequence)];

        /// <summary>
        /// The freshest drop within <paramref name="radius"/> of <paramref name="from"/>, measured
        /// on the ground plane and up to 2 m apart in height; the freshest leads towards the
        /// wounded.
        /// </summary>
        public bool TryFindFreshestNear(Vector3 from, float radius, out int sequence)
        {
            float radiusSquared = radius * radius;
            for (int i = Count - 1; i >= 0; i--)
            {
                Vector3 offset = _positions[Slot(i)] - from;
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
        /// Moves <paramref name="sequence"/> forward along its segment, drop by drop, until the walk
        /// covers <paramref name="stride"/> metres or the segment ends. False when the drop is gone or
        /// already the last of its segment: the trail ends there.
        /// </summary>
        public bool TryWalk(ref int sequence, float stride, out Vector3 point)
        {
            if (!Contains(sequence))
            {
                point = default;
                return false;
            }

            int segment = SegmentOf(sequence);
            int current = sequence;
            float walked = 0f;
            while (walked < stride && current + 1 < NextSequence && SegmentOf(current + 1) == segment)
            {
                walked += Vector3.Distance(PositionOf(current), PositionOf(current + 1));
                current++;
            }

            point = PositionOf(current);
            if (current == sequence)
            {
                return false;
            }

            sequence = current;
            return true;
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
