using System;

namespace LaoWu.Core
{
    /// <summary>Small deterministic PRNG (xorshift32) so the simulation behaves the same everywhere.</summary>
    public struct Rng
    {
        private uint _state;

        public Rng(uint seed)
        {
            _state = seed == 0u ? 0x9E3779B9u : seed;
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

        public float NextFloat()
        {
            return (NextUInt() & 0xFFFFFF) / 16777216f;
        }

        public float Range(float min, float max)
        {
            return min + (max - min) * NextFloat();
        }

        public int Range(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            return minInclusive + (int)(NextUInt() % (uint)(maxExclusive - minInclusive));
        }

        public bool Chance(float p)
        {
            return NextFloat() < p;
        }

        public float Angle()
        {
            return Range(0f, (float)(Math.PI * 2.0));
        }
    }
}
