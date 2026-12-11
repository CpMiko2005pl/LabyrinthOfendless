namespace LabyrinthOfEndless.Maze.Generation
{
    /// <summary>
    /// Stable integer hashing and value noise. Everything here is a pure function of its
    /// arguments, so per-tile values do not depend on the order in which they are asked for.
    /// </summary>
    public static class MazeHash
    {
        private const float ToUnit = 1f / 16777216f;

        public static uint Hash(int seed, int x, int y)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u + 0x7F4A7C15u;
                h ^= (uint)x * 0x85EBCA77u;
                h = ((h << 13) | (h >> 19)) * 0xC2B2AE3Du;
                h ^= (uint)y * 0x27D4EB2Fu;
                h = ((h << 13) | (h >> 19)) * 0x165667B1u;
                return Finish(h);
            }
        }

        public static uint Hash(int seed, int x, int y, int z)
        {
            unchecked
            {
                uint h = Hash(seed, x, y);
                h ^= (uint)z * 0x9E3779B1u;
                h = ((h << 15) | (h >> 17)) * 0x85EBCA77u;
                return Finish(h);
            }
        }

        /// <summary>Derives an independent seed from a seed and a small salt.</summary>
        public static int Combine(int seed, int salt)
        {
            return unchecked((int)Hash(seed, salt, 0x5BD1E995));
        }

        /// <summary>Uniform value in [0, 1) for a lattice point.</summary>
        public static float Value01(int seed, int x, int y)
        {
            return (Hash(seed, x, y) >> 8) * ToUnit;
        }

        public static float Value01(int seed, int x, int y, int z)
        {
            return (Hash(seed, x, y, z) >> 8) * ToUnit;
        }

        /// <summary>Smooth value noise in [0, 1]; one lattice cell per unit of input.</summary>
        public static float Noise2(int seed, float x, float y)
        {
            int x0 = FastFloor(x);
            int y0 = FastFloor(y);
            float fx = Smooth(x - x0);
            float fy = Smooth(y - y0);

            float a = Value01(seed, x0, y0);
            float b = Value01(seed, x0 + 1, y0);
            float c = Value01(seed, x0, y0 + 1);
            float d = Value01(seed, x0 + 1, y0 + 1);

            float bottom = a + (b - a) * fx;
            float top = c + (d - c) * fx;
            return bottom + (top - bottom) * fy;
        }

        /// <summary>Smooth value noise in [0, 1] over three dimensions.</summary>
        public static float Noise3(int seed, float x, float y, float z)
        {
            int x0 = FastFloor(x);
            int y0 = FastFloor(y);
            int z0 = FastFloor(z);
            float fx = Smooth(x - x0);
            float fy = Smooth(y - y0);
            float fz = Smooth(z - z0);

            float low = Lerp2(seed, x0, y0, z0, fx, fy);
            float high = Lerp2(seed, x0, y0, z0 + 1, fx, fy);
            return low + (high - low) * fz;
        }

        /// <summary>Sum of octaves of <see cref="Noise2"/>, normalised back to [0, 1].</summary>
        public static float Fractal2(int seed, float x, float y, int octaves)
        {
            float sum = 0f;
            float weight = 1f;
            float total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise2(seed + i * 1013, x, y) * weight;
                total += weight;
                weight *= 0.5f;
                x *= 2f;
                y *= 2f;
            }

            return total > 0f ? sum / total : 0f;
        }

        /// <summary>Sum of octaves of <see cref="Noise3"/>, normalised back to [0, 1].</summary>
        public static float Fractal3(int seed, float x, float y, float z, int octaves)
        {
            float sum = 0f;
            float weight = 1f;
            float total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise3(seed + i * 1013, x, y, z) * weight;
                total += weight;
                weight *= 0.5f;
                x *= 2f;
                y *= 2f;
                z *= 2f;
            }

            return total > 0f ? sum / total : 0f;
        }

        private static float Lerp2(int seed, int x0, int y0, int z, float fx, float fy)
        {
            float a = Value01(seed, x0, y0, z);
            float b = Value01(seed, x0 + 1, y0, z);
            float c = Value01(seed, x0, y0 + 1, z);
            float d = Value01(seed, x0 + 1, y0 + 1, z);
            float bottom = a + (b - a) * fx;
            float top = c + (d - c) * fx;
            return bottom + (top - bottom) * fy;
        }

        private static uint Finish(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }

        private static int FastFloor(float value)
        {
            int truncated = (int)value;
            return value < truncated ? truncated - 1 : truncated;
        }

        private static float Smooth(float t)
        {
            return t * t * (3f - 2f * t);
        }
    }
}
