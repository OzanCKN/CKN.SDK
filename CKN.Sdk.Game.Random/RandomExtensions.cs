using System;
using CKN.Sdk.Game.Math;

namespace CKN.Sdk.Game.Random
{
    /// <summary>
    /// Distribution helpers for any <see cref="IRandomSource"/> struct. All of them are exact integer algorithms with
    /// no modulo bias and no floating point, so the same seed yields the same results everywhere.
    /// </summary>
    public static class RandomExtensions
    {
        /// <summary>Returns a uniformly distributed 32-bit value (the high half of the next 64-bit output).</summary>
        public static uint NextUInt32<TSource>(this ref TSource source)
            where TSource : struct, IRandomSource
            => (uint)(source.NextUInt64() >> 32);

        /// <summary>Returns <see langword="true"/> or <see langword="false"/> with equal probability.</summary>
        public static bool NextBoolean<TSource>(this ref TSource source)
            where TSource : struct, IRandomSource
            => (source.NextUInt64() >> 63) != 0;

        /// <summary>Returns a uniform integer in [0, <paramref name="maxExclusive"/>) without modulo bias (Lemire's method).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxExclusive"/> is not positive.</exception>
        public static int NextInt<TSource>(this ref TSource source, int maxExclusive)
            where TSource : struct, IRandomSource
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "The bound must be positive.");
            }

            return (int)NextUInt32Below(ref source, (uint)maxExclusive);
        }

        /// <summary>Returns a uniform integer in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>).</summary>
        /// <exception cref="ArgumentOutOfRangeException">The range is empty.</exception>
        public static int NextInt<TSource>(this ref TSource source, int minInclusive, int maxExclusive)
            where TSource : struct, IRandomSource
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "The range must not be empty.");
            }

            uint range = unchecked((uint)(maxExclusive - minInclusive));
            return unchecked(minInclusive + (int)NextUInt32Below(ref source, range));
        }

        /// <summary>Returns a uniform 64-bit integer in [0, <paramref name="maxExclusive"/>) (masked rejection sampling).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxExclusive"/> is not positive.</exception>
        public static long NextLong<TSource>(this ref TSource source, long maxExclusive)
            where TSource : struct, IRandomSource
        {
            if (maxExclusive <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), maxExclusive, "The bound must be positive.");
            }

            ulong bound = (ulong)maxExclusive;
            ulong mask = bound - 1;
            mask |= mask >> 1;
            mask |= mask >> 2;
            mask |= mask >> 4;
            mask |= mask >> 8;
            mask |= mask >> 16;
            mask |= mask >> 32;
            while (true)
            {
                // At most 2 draws on average: the mask is less than twice the bound.
                ulong candidate = source.NextUInt64() & mask;
                if (candidate < bound)
                {
                    return (long)candidate;
                }
            }
        }

        /// <summary>
        /// Returns <see langword="true"/> with probability exactly <paramref name="numerator"/> / <paramref name="denominator"/>
        /// (for example a 15 % critical hit as 15 / 100).
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">The denominator is not positive or the numerator is negative.</exception>
        public static bool NextChance<TSource>(this ref TSource source, int numerator, int denominator)
            where TSource : struct, IRandomSource
        {
            if (denominator <= 0 || numerator < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(denominator), "The probability must be numerator / denominator with numerator >= 0 and denominator > 0.");
            }

            return numerator >= denominator || NextInt(ref source, denominator) < numerator;
        }

        /// <summary>Returns a uniform fixed-point fraction in [0, 1) with full 16-bit resolution.</summary>
        public static Fixed64 NextFixed01<TSource>(this ref TSource source)
            where TSource : struct, IRandomSource
            => Fixed64.FromRaw((long)(source.NextUInt64() >> (64 - Fixed64.FractionalBits)));

        /// <summary>Returns a uniform fixed-point value in [<paramref name="minInclusive"/>, <paramref name="maxExclusive"/>) on the 1/65536 grid.</summary>
        /// <exception cref="ArgumentOutOfRangeException">The range is empty.</exception>
        public static Fixed64 NextFixed<TSource>(this ref TSource source, Fixed64 minInclusive, Fixed64 maxExclusive)
            where TSource : struct, IRandomSource
        {
            if (maxExclusive <= minInclusive)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "The range must not be empty.");
            }

            long span = unchecked(maxExclusive.RawValue - minInclusive.RawValue);
            if (span <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxExclusive), "The range is too large.");
            }

            return Fixed64.FromRaw(minInclusive.RawValue + NextLong(ref source, span));
        }

        /// <summary>Shuffles <paramref name="items"/> in place (Fisher–Yates); every permutation is equally likely.</summary>
        public static void Shuffle<TSource, TItem>(this ref TSource source, Span<TItem> items)
            where TSource : struct, IRandomSource
        {
            for (int i = items.Length - 1; i > 0; i--)
            {
                int j = NextInt(ref source, i + 1);
                TItem swap = items[i];
                items[i] = items[j];
                items[j] = swap;
            }
        }

        /// <summary>Picks an index with probability proportional to its weight.</summary>
        /// <param name="source">Generator.</param>
        /// <param name="weights">Non-negative weights; at least one must be positive.</param>
        /// <returns>The chosen index. Zero-weight entries are never chosen.</returns>
        /// <exception cref="ArgumentException">A weight is negative, all weights are zero, or the total overflows.</exception>
        public static int WeightedPick<TSource>(this ref TSource source, ReadOnlySpan<int> weights)
            where TSource : struct, IRandomSource
        {
            long total = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] < 0)
                {
                    throw new ArgumentException("Weights must not be negative.", nameof(weights));
                }

                total += weights[i];
            }

            if (total == 0)
            {
                throw new ArgumentException("At least one weight must be positive.", nameof(weights));
            }

            long roll = NextLong(ref source, total);
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= weights[i];
                if (roll < 0)
                {
                    return i;
                }
            }

            return weights.Length - 1; // unreachable: roll < total
        }

        /// <summary>Picks an index with probability proportional to its 64-bit weight.</summary>
        /// <exception cref="ArgumentException">A weight is negative, all weights are zero, or the total overflows.</exception>
        public static int WeightedPick<TSource>(this ref TSource source, ReadOnlySpan<long> weights)
            where TSource : struct, IRandomSource
        {
            long total = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] < 0)
                {
                    throw new ArgumentException("Weights must not be negative.", nameof(weights));
                }

                total = unchecked(total + weights[i]);
                if (total < 0)
                {
                    throw new ArgumentException("The total weight overflows a 64-bit integer.", nameof(weights));
                }
            }

            if (total == 0)
            {
                throw new ArgumentException("At least one weight must be positive.", nameof(weights));
            }

            long roll = NextLong(ref source, total);
            for (int i = 0; i < weights.Length; i++)
            {
                roll -= weights[i];
                if (roll < 0)
                {
                    return i;
                }
            }

            return weights.Length - 1;
        }

        // Lemire, "Fast Random Integer Generation in an Interval" (2019): multiply, then reject the biased low part.
        private static uint NextUInt32Below<TSource>(ref TSource source, uint range)
            where TSource : struct, IRandomSource
        {
            uint x = NextUInt32(ref source);
            ulong product = (ulong)x * range;
            uint low = (uint)product;
            if (low < range)
            {
                uint threshold = unchecked(0u - range) % range;
                while (low < threshold)
                {
                    x = NextUInt32(ref source);
                    product = (ulong)x * range;
                    low = (uint)product;
                }
            }

            return (uint)(product >> 32);
        }
    }
}
