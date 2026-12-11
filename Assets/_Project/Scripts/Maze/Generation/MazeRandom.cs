namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Small deterministic generator (PCG32). The maze never uses UnityEngine.Random, so the
    /// same seed gives the same region on any thread and in any order of calls from outside.
    /// It is a mutable struct: pass it by reference.
    /// </summary>
    public struct MazeRandom
    {
        private const ulong Multiplier = 6364136223846793005UL;
        private const ulong Increment = 1442695040888963407UL;

        private ulong _state;

        /// <param name="seed">World or region seed.</param>
        /// <param name="stream">Separates independent sequences drawn from the same seed.</param>
        public MazeRandom(int seed, int stream = 0)
        {
            unchecked
            {
                _state = ((ulong)MazeHash.Hash(seed, stream, 0x2545F491) << 32) | MazeHash.Hash(stream, seed, 0x61C88647);
                _state += Increment;
            }

            NextUInt();
        }

        public uint NextUInt()
        {
            unchecked
            {
                ulong old = _state;
                _state = old * Multiplier + Increment;
                uint shifted = (uint)(((old >> 18) ^ old) >> 27);
                int rotation = (int)(old >> 59);
                return (shifted >> rotation) | (shifted << ((-rotation) & 31));
            }
        }

        /// <summary>Integer in [minInclusive, maxExclusive). Returns the minimum for an empty range.</summary>
        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
            {
                return minInclusive;
            }

            uint span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(((ulong)NextUInt() * span) >> 32);
        }

        /// <summary>Float in [0, 1).</summary>
        public float NextFloat()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        /// <summary>True with the given probability.</summary>
        public bool Chance(float probability)
        {
            return NextFloat() < probability;
        }
    }
}
