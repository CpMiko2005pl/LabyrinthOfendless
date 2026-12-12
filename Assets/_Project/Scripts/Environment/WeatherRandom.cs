namespace LabyrinthOfEndless.Environment
{
    /// <summary>
    /// A small, fast random sequence for the weather (xorshift32). The same seed always gives
    /// the same weather, and nothing touches <c>UnityEngine.Random</c>, which gameplay owns.
    /// </summary>
    public struct WeatherRandom
    {
        private uint _state;

        public WeatherRandom(uint seed)
        {
            // Spread nearby seeds apart and never start from zero, where xorshift stays stuck.
            uint state = seed * 0x9E3779B9u + 0x7F4A7C15u;
            state ^= state >> 16;
            state *= 0x85EBCA6Bu;
            state ^= state >> 13;
            _state = state != 0u ? state : 0x6D2B79F5u;
        }

        /// <summary>The next value in 0..1 (1 excluded).</summary>
        public float NextFloat()
        {
            return (NextUInt() >> 8) * (1f / 16777216f);
        }

        /// <summary>The next value between <paramref name="min"/> and <paramref name="max"/>.</summary>
        public float Range(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }
    }
}
