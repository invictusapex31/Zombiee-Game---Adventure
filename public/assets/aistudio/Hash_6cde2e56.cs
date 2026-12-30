using System;
using System.Collections.Generic;

namespace Wildbrush.Core
{
    /// <summary>
    /// Deterministic "random": every decision asks the hash a question by name. There is no running
    /// generator, so adding a decision or drawing elsewhere never shifts the others.
    /// Same numbers as Cloud Town's core/hash.ts.
    /// </summary>
    public struct Hash
    {
        private const uint FnvOffset = 2166136261u;
        private const uint FnvPrime = 16777619u;
        private uint h;

        public static Hash Seeded(int seed) => new Hash { h = FnvOffset }.Add(seed);

        public static Hash Start() => new Hash { h = FnvOffset };

        public Hash Add(string part)
        {
            unchecked
            {
                foreach (char c in part) h = (h ^ c) * FnvPrime;
            }
            return this;
        }

        public Hash Add(double part)
        {
            unchecked
            {
                // Rounded to 1/64 so float noise cannot change a decision.
                int n = (int)Math.Floor(part * 64 + 0.5);
                h = (h ^ (uint)(n & 255)) * FnvPrime;
                h = (h ^ (uint)((n >> 8) & 255)) * FnvPrime;
                h = (h ^ (uint)((n >> 16) & 65535)) * FnvPrime;
            }
            return this;
        }

        public uint Value
        {
            get
            {
                unchecked
                {
                    uint x = h;
                    x ^= x >> 15;
                    x *= 2246822519u;
                    x ^= x >> 13;
                    x *= 3266489917u;
                    return x ^ (x >> 16);
                }
            }
        }

        /// <summary>Float in [0, 1).</summary>
        public double Unit => Value / 4294967296.0;

        public static T Pick<T>(IReadOnlyList<T> items, double r) =>
            items[Math.Max(0, Math.Min(items.Count - 1, (int)Math.Floor(r * items.Count)))];
    }
}
