using System;

namespace ArrowQuest.Util
{
    /// <summary>
    /// Small, fast and fully deterministic PRNG (SplitMix64 seeding + xorshift64*).
    /// System.Random is not guaranteed to produce identical sequences on Mono, IL2CPP
    /// and .NET, so level generation uses this class to make levels reproducible on every
    /// platform from the same seed.
    /// </summary>
    public sealed class DeterministicRandom
    {
        private ulong _state;

        public DeterministicRandom(int seed) : this((ulong)(uint)seed) { }

        public DeterministicRandom(ulong seed)
        {
            // SplitMix64 to spread low-entropy seeds (1, 2, 3...) over the state space.
            ulong z = seed + 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            _state = z == 0 ? 0x2545F4914F6CDD1DUL : z;
        }

        public ulong NextULong()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>Returns an int in [minInclusive, maxExclusive).</summary>
        public int Next(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            ulong range = (ulong)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextULong() % range);
        }

        /// <summary>Returns a double in [0, 1).</summary>
        public double NextDouble()
        {
            return (NextULong() >> 11) * (1.0 / 9007199254740992.0);
        }

        public void Shuffle<T>(T[] array)
        {
            for (int i = array.Length - 1; i > 0; i--)
            {
                int j = Next(0, i + 1);
                T tmp = array[i];
                array[i] = array[j];
                array[j] = tmp;
            }
        }

        /// <summary>Combines integers into a stable seed (FNV-1a style).</summary>
        public static int CombineSeed(params int[] values)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (int v in values)
                {
                    hash ^= (uint)v;
                    hash *= 16777619;
                    hash ^= hash >> 13;
                }
                return (int)(hash & 0x7FFFFFFF);
            }
        }
    }
}
