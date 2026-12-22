namespace CKN.Sdk.Game.Math
{
    /// <summary>
    /// 128-bit integer helpers built from 64-bit operations. netstandard2.1 has neither <c>Int128</c> nor
    /// <c>Math.BigMul</c>, and Unity IL2CPP must produce the same bits as .NET, so the wide arithmetic is spelled out here.
    /// </summary>
    internal static class WideMath
    {
        /// <summary>Unsigned 64 × 64 → 128-bit multiplication.</summary>
        /// <returns>The high 64 bits; <paramref name="low"/> receives the low 64 bits.</returns>
        internal static ulong MultiplyHigh(ulong a, ulong b, out ulong low)
        {
            ulong aLow = (uint)a;
            ulong aHigh = a >> 32;
            ulong bLow = (uint)b;
            ulong bHigh = b >> 32;

            ulong lowLow = aLow * bLow;
            ulong lowHigh = aLow * bHigh;
            ulong highLow = aHigh * bLow;
            ulong highHigh = aHigh * bHigh;

            // At most 3 · (2^32 − 1), so this cannot overflow.
            ulong middle = (lowLow >> 32) + (uint)lowHigh + (uint)highLow;
            low = (middle << 32) | (uint)lowLow;
            return highHigh + (lowHigh >> 32) + (highLow >> 32) + (middle >> 32);
        }

        /// <summary>Signed 64 × 64 → 128-bit multiplication (two's complement).</summary>
        /// <returns>The high 64 bits; <paramref name="low"/> receives the low 64 bits.</returns>
        internal static long MultiplySigned(long a, long b, out ulong low)
        {
            bool negative = (a < 0) ^ (b < 0);
            ulong high = MultiplyHigh(Magnitude(a), Magnitude(b), out low);
            if (negative)
            {
                Negate(ref high, ref low);
            }

            return unchecked((long)high);
        }

        /// <summary>
        /// Divides the unsigned 128-bit value (<paramref name="high"/>, <paramref name="low"/>) by <paramref name="divisor"/>.
        /// Requires <paramref name="high"/> &lt; <paramref name="divisor"/> so the quotient fits in 64 bits.
        /// </summary>
        /// <remarks>
        /// Knuth's algorithm D specialised to two 32-bit quotient digits ("divlu" in Hacker's Delight, 2nd ed., §9-4): the
        /// divisor is normalised so its top bit is set, each quotient digit is estimated with one hardware 64-bit division
        /// and corrected at most twice. Integer division is exact on every platform, so the result is deterministic; this
        /// replaced a 64-step shift-subtract loop that cost roughly ten times as much (see the Sprint 8 benchmark notes).
        /// </remarks>
        internal static ulong Divide(ulong high, ulong low, ulong divisor, out ulong remainder)
        {
            if (high == 0)
            {
                ulong quotient = low / divisor;
                remainder = low - (quotient * divisor);
                return quotient;
            }

            const ulong DigitBase = 1ul << 32;
            const ulong DigitMask = DigitBase - 1;

            int shift = LeadingZeroCount(divisor);
            ulong normalizedDivisor = divisor << shift;
            ulong divisorHigh = normalizedDivisor >> 32;
            ulong divisorLow = normalizedDivisor & DigitMask;

            // Shift the dividend by the same amount. The mask is zero when shift is 0, because C# masks a shift count of 64
            // to 0 and the low word would otherwise be OR-ed in unshifted.
            ulong dividendHigh = (high << shift) | ((low >> (64 - shift)) & unchecked((ulong)(-(long)shift >> 63)));
            ulong dividendLow = low << shift;
            ulong digit1 = dividendLow >> 32;
            ulong digit0 = dividendLow & DigitMask;

            ulong quotient1 = dividendHigh / divisorHigh;
            ulong partial = dividendHigh - (quotient1 * divisorHigh);
            while (quotient1 >= DigitBase || quotient1 * divisorLow > ((partial << 32) | digit1))
            {
                quotient1--;
                partial += divisorHigh;
                if (partial >= DigitBase)
                {
                    break;
                }
            }

            // The true value is below the divisor, so wrapping arithmetic yields it exactly.
            ulong middle = unchecked((dividendHigh << 32) + digit1 - (quotient1 * normalizedDivisor));

            ulong quotient0 = middle / divisorHigh;
            partial = middle - (quotient0 * divisorHigh);
            while (quotient0 >= DigitBase || quotient0 * divisorLow > ((partial << 32) | digit0))
            {
                quotient0--;
                partial += divisorHigh;
                if (partial >= DigitBase)
                {
                    break;
                }
            }

            remainder = unchecked((middle << 32) + digit0 - (quotient0 * normalizedDivisor)) >> shift;
            return (quotient1 << 32) | quotient0;
        }

        /// <summary>Floor of the square root of a 64-bit value.</summary>
        /// <remarks>
        /// A 768-entry table indexed by the top ten significant bits gives a seed x₀ with ⌊√v⌋ ≤ x₀ ≤ √v · (1 + 2^-9).
        /// Integer Newton from above never undershoots the floor, and its error shrinks to at most √v · 2^-19 after one step
        /// and below 2^-7 after the second, so x₂ is ⌊√v⌋ or ⌊√v⌋ + 1 (the second case is the classic s² + 2s oscillation).
        /// One branch-free compare removes that unit. About fourteen times faster than the bit-by-bit method it replaced
        /// (Sprint 8 benchmark); <see cref="SqrtBitwise"/> remains as the table builder.
        /// </remarks>
        internal static ulong Sqrt(ulong value)
        {
            if (value < 2)
            {
                return value;
            }

            // An even shift keeps the root exact: √(value · 4^h) = √value · 2^h, and ⌊√value⌋ = ⌊√(value · 4^h)⌋ >> h.
            int shift = LeadingZeroCount(value) & ~1;
            int index = (int)((value << shift) >> 54) - SqrtSeeds.FirstIndex;
            ulong estimate = SqrtSeeds.Table[index] >> (shift >> 1);
            estimate = (estimate + (value / estimate)) >> 1;
            estimate = (estimate + (value / estimate)) >> 1;
            if (estimate > uint.MaxValue)
            {
                // ⌊√value⌋ ≤ 2^32 − 1 for any 64-bit value; clamping also keeps the square below from overflowing.
                estimate = uint.MaxValue;
            }

            // value − estimate² lies in (−2^33, 2^33) here, so its sign bit says whether estimate is one too large.
            return estimate - (unchecked(value - (estimate * estimate)) >> 63);
        }

        /// <summary>Floor of the square root of a 64-bit value, one result bit per step.</summary>
        /// <remarks>Slow but obviously correct; used only to build <see cref="SqrtSeeds.Table"/> once at type initialisation.</remarks>
        internal static ulong SqrtBitwise(ulong value)
        {
            ulong result = 0;
            ulong bit = 1ul << 62;
            while (bit > value)
            {
                bit >>= 2;
            }

            while (bit != 0)
            {
                if (value >= result + bit)
                {
                    value -= result + bit;
                    result = (result >> 1) + bit;
                }
                else
                {
                    result >>= 1;
                }

                bit >>= 2;
            }

            return result;
        }

        /// <summary>Floor of the square root of the unsigned 128-bit value (<paramref name="high"/>, <paramref name="low"/>).</summary>
        /// <remarks>
        /// The value is normalised by an even shift, the 64-bit root of the high word seeds one Newton step (relative error
        /// of the seed below 2^-31, so the step leaves at most three units of excess), and a multiply-compare loop removes
        /// the excess before the root is shifted back.
        /// </remarks>
        internal static ulong Sqrt(ulong high, ulong low)
        {
            if (high == 0)
            {
                return Sqrt(low);
            }

            int shift = LeadingZeroCount(high) & ~1;
            ulong normalizedHigh = (high << shift) | ((low >> (64 - shift)) & unchecked((ulong)(-(long)shift >> 63)));
            ulong normalizedLow = low << shift;
            int rootShift = shift >> 1;

            if (normalizedHigh >= ulong.MaxValue - 1)
            {
                // The root is 2^64 − 2 or 2^64 − 1 here and the seed below could not exceed the high word, as Divide
                // requires. (2^64 − 1)^2 = 2^128 − 2^65 + 1, i.e. high word 2^64 − 2 and low word 1.
                ulong top = normalizedHigh == ulong.MaxValue || normalizedLow >= 1 ? ulong.MaxValue : ulong.MaxValue - 1;
                return top >> rootShift;
            }

            // √(high · 2^64) ≤ √n < (⌊√high⌋ + 1) · 2^32 ≤ 2^64 − 1, and normalizedHigh < (⌊√high⌋ + 1)^2 ≤ seed.
            ulong rootOfHigh = Sqrt(normalizedHigh);
            ulong estimate = rootOfHigh >= uint.MaxValue ? ulong.MaxValue : (rootOfHigh + 1) << 32;
            ulong quotient = Divide(normalizedHigh, normalizedLow, estimate, out _);
            // (estimate + quotient) / 2 without overflowing 64 bits.
            estimate = (estimate >> 1) + (quotient >> 1) + (estimate & quotient & 1);

            while (true)
            {
                ulong squareHigh = MultiplyHigh(estimate, estimate, out ulong squareLow);
                if (squareHigh < normalizedHigh || (squareHigh == normalizedHigh && squareLow <= normalizedLow))
                {
                    return estimate >> rootShift;
                }

                estimate--;
            }
        }

        /// <summary>Square root rounded to the nearest integer (halves round up).</summary>
        internal static ulong SqrtRounded(ulong value)
        {
            ulong root = Sqrt(value);
            // √n ≥ root + 0.5 ⇔ n − root² > root. The remainder is at most 2·root < 2^33, so root − remainder is a small
            // signed number and its sign bit is the round-up flag (branch-free: the flag is data-dependent and unpredictable).
            return root + (unchecked(root - (value - (root * root))) >> 63);
        }

        /// <summary>Square root of a 128-bit value rounded to the nearest integer.</summary>
        internal static ulong SqrtRounded(ulong high, ulong low)
        {
            ulong root = Sqrt(high, low);
            ulong squareHigh = MultiplyHigh(root, root, out ulong squareLow);
            ulong differenceLow = unchecked(low - squareLow);
            ulong differenceHigh = unchecked(high - squareHigh - (low < squareLow ? 1ul : 0ul));
            bool roundUp = differenceHigh != 0 || differenceLow > root;
            return roundUp && root != ulong.MaxValue ? root + 1 : root;
        }

        /// <summary>Compares two signed 128-bit values.</summary>
        internal static int CompareSigned(long highA, ulong lowA, long highB, ulong lowB)
        {
            if (highA != highB)
            {
                return highA < highB ? -1 : 1;
            }

            return lowA == lowB ? 0 : (lowA < lowB ? -1 : 1);
        }

        /// <summary>Adds two unsigned 128-bit values (wrapping).</summary>
        internal static void Add(ref ulong high, ref ulong low, ulong addHigh, ulong addLow)
        {
            ulong sum = unchecked(low + addLow);
            high = unchecked(high + addHigh + (sum < low ? 1ul : 0ul));
            low = sum;
        }

        /// <summary>Two's complement negation of a 128-bit value.</summary>
        internal static void Negate(ref ulong high, ref ulong low)
        {
            low = unchecked(~low + 1);
            high = unchecked(~high + (low == 0 ? 1ul : 0ul));
        }

        /// <summary>Absolute value as an unsigned number; correct for <see cref="long.MinValue"/>.</summary>
        internal static ulong Magnitude(long value) => value < 0 ? unchecked((ulong)(-value)) : (ulong)value;

        /// <summary>Number of leading zero bits (64 for zero).</summary>
        /// <remarks>
        /// Binary search. netstandard2.1 has no <c>BitOperations</c>; a branch-free smear-and-popcount variant was measured
        /// and is about 50 % slower here, because simulation values cluster in a few magnitudes and the branches predict well.
        /// </remarks>
        internal static int LeadingZeroCount(ulong value)
        {
            if (value == 0)
            {
                return 64;
            }

            int count = 0;
            if ((value & 0xFFFFFFFF00000000ul) == 0)
            {
                count += 32;
                value <<= 32;
            }

            if ((value & 0xFFFF000000000000ul) == 0)
            {
                count += 16;
                value <<= 16;
            }

            if ((value & 0xFF00000000000000ul) == 0)
            {
                count += 8;
                value <<= 8;
            }

            if ((value & 0xF000000000000000ul) == 0)
            {
                count += 4;
                value <<= 4;
            }

            if ((value & 0xC000000000000000ul) == 0)
            {
                count += 2;
                value <<= 2;
            }

            if ((value & 0x8000000000000000ul) == 0)
            {
                count += 1;
            }

            return count;
        }
    }
}
