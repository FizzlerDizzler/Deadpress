using System;
using System.Collections.Generic;

namespace Deadpress.Core
{
    /// <summary>
    /// Deterministic Mulberry32 PRNG matching the DEADPRESS TypeScript engine.
    /// Never delegates to System.Random or UnityEngine.Random.
    /// </summary>
    public sealed class SeededRng
    {
        private readonly uint _seed;
        private uint _state;
        private int _seedStep;

        public uint Seed
        {
            get { return _seed; }
        }

        public uint State
        {
            get { return _state; }
        }

        public int SeedStep
        {
            get { return _seedStep; }
        }

        public SeededRng(uint seed)
        {
            _seed = seed;
            _state = seed;
            _seedStep = 0;
        }

        /// <summary>Returns a deterministic double in [0.0, 1.0).</summary>
        public double NextDouble()
        {
            unchecked
            {
                _seedStep += 1;
                _state += 0x6D2B79F5u;
                uint t = (_state ^ (_state >> 15)) * (1u | _state);
                t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                uint raw = t ^ (t >> 14);
                return raw / 4294967296.0;
            }
        }

        /// <summary>Returns a deterministic float in [0.0f, 1.0f).</summary>
        public float NextFloat()
        {
            float value = (float)NextDouble();
            if (value >= 1.0f)
            {
                return 0.99999994f;
            }
            return value;
        }

        /// <summary>Returns an integer in [0, maxExclusive).</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxExclusive),
                    maxExclusive,
                    "NextInt requires a positive bound.");
            }
            return (int)Math.Floor(NextDouble() * maxExclusive);
        }

        /// <summary>Returns an integer in [min, maxInclusive].</summary>
        public int NextRange(int min, int maxInclusive)
        {
            if (maxInclusive < min)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxInclusive),
                    maxInclusive,
                    "NextRange requires maxInclusive >= min.");
            }
            long span = (long)maxInclusive - (long)min + 1L;
            if (span <= 0 || span > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(maxInclusive), "Range span exceeds Int32.");
            }
            return min + NextInt((int)span);
        }

        /// <summary>Returns the chosen index from a list of non-negative weights.</summary>
        public int PickWeighted(IReadOnlyList<float> weights)
        {
            if (weights == null || weights.Count == 0)
            {
                throw new ArgumentException("Weights list must be non-empty.", nameof(weights));
            }

            double total = 0.0;
            for (int i = 0; i < weights.Count; i++)
            {
                float w = weights[i];
                if (w > 0f)
                {
                    total += w;
                }
            }

            if (total <= 0.0)
            {
                throw new ArgumentException("Weights list has no positive weight.", nameof(weights));
            }

            double roll = NextDouble() * total;
            int lastPositive = weights.Count - 1;
            for (int i = 0; i < weights.Count; i++)
            {
                float w = weights[i];
                if (w <= 0f)
                {
                    continue;
                }
                lastPositive = i;
                roll -= w;
                if (roll <= 0.0)
                {
                    return i;
                }
            }

            return lastPositive;
        }

        /// <summary>Returns the chosen item using the supplied weight selector.</summary>
        public T PickWeighted<T>(IReadOnlyList<T> items, Func<T, float> weightSelector)
        {
            if (items == null || items.Count == 0)
            {
                throw new ArgumentException("Items list must be non-empty.", nameof(items));
            }
            if (weightSelector == null)
            {
                throw new ArgumentNullException(nameof(weightSelector));
            }

            double total = 0.0;
            for (int i = 0; i < items.Count; i++)
            {
                float w = weightSelector(items[i]);
                if (w > 0f)
                {
                    total += w;
                }
            }

            if (total <= 0.0)
            {
                throw new ArgumentException("Items pool has no positive weight.", nameof(items));
            }

            double roll = NextDouble() * total;
            int lastPositive = items.Count - 1;
            for (int i = 0; i < items.Count; i++)
            {
                float w = weightSelector(items[i]);
                if (w <= 0f)
                {
                    continue;
                }
                lastPositive = i;
                roll -= w;
                if (roll <= 0.0)
                {
                    return items[i];
                }
            }

            return items[lastPositive];
        }

        /// <summary>In-place Fisher-Yates shuffle.</summary>
        public void Shuffle<T>(IList<T> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                T tmp = items[i];
                items[i] = items[j];
                items[j] = tmp;
            }
        }

        /// <summary>Returns an exact copy of this RNG at the same step and state.</summary>
        public SeededRng Clone()
        {
            SeededRng copy = new SeededRng(_seed);
            copy._state = _state;
            copy._seedStep = _seedStep;
            return copy;
        }
    }
}
