namespace CKN.Sdk.Game.Math
{
    /// <summary>
    /// Deterministic replacements for <c>System.Math</c> on <see cref="Fixed64"/>: square root, sine, cosine and atan2,
    /// computed with integer algorithms and lookup tables only (DET-02).
    /// </summary>
    public static class FixedMath
    {
        /// <summary>Square root, rounded to the nearest Q48.16 value.</summary>
        /// <remarks>
        /// Defined for every input: a negative argument returns 0, so a rounding error of −ε can never crash a match.
        /// Exact for the whole range thanks to a 128-bit intermediate.
        /// </remarks>
        public static Fixed64 Sqrt(Fixed64 value)
        {
            long raw = value.RawValue;
            if (raw <= 0)
            {
                return Fixed64.Zero;
            }

            // sqrt(raw / 2^16) · 2^16 = sqrt(raw · 2^16).
            ulong magnitude = (ulong)raw;
            ulong root = magnitude < (1ul << 47)
                ? WideMath.SqrtRounded(magnitude << Fixed64.FractionalBits)
                : WideMath.SqrtRounded(magnitude >> (64 - Fixed64.FractionalBits), magnitude << Fixed64.FractionalBits);
            return Fixed64.FromRaw((long)root);
        }

        /// <summary>Sine of a binary angle, from the quarter-wave table (error ≤ 1/65536).</summary>
        public static Fixed64 Sin(FixedAngle angle)
        {
            int units = angle.Units;
            int quadrant = units >> 14;
            int index = units & (TrigTables.QuarterTurn - 1);
            int[] table = TrigTables.QuarterSine;
            switch (quadrant)
            {
                case 0:
                    return Fixed64.FromRaw(table[index]);
                case 1:
                    return Fixed64.FromRaw(table[TrigTables.QuarterTurn - index]);
                case 2:
                    return Fixed64.FromRaw(-table[index]);
                default:
                    return Fixed64.FromRaw(-table[TrigTables.QuarterTurn - index]);
            }
        }

        /// <summary>Cosine of a binary angle.</summary>
        public static Fixed64 Cos(FixedAngle angle) => Sin(angle + FixedAngle.QuarterTurn);

        /// <summary>Sine of an angle in radians (via the nearest binary angle).</summary>
        public static Fixed64 Sin(Fixed64 radians) => Sin(FixedAngle.FromRadians(radians));

        /// <summary>Cosine of an angle in radians (via the nearest binary angle).</summary>
        public static Fixed64 Cos(Fixed64 radians) => Cos(FixedAngle.FromRadians(radians));

        /// <summary>
        /// Direction of the vector (<paramref name="x"/>, <paramref name="y"/>) as a binary angle, like
        /// <c>atan2(y, x)</c>. Returns <see cref="FixedAngle.Zero"/> for the zero vector.
        /// </summary>
        /// <remarks>
        /// CORDIC in vectoring mode with 31 iterations on values normalised to about 2^40, so the result is accurate to
        /// the angle resolution for any input magnitude.
        /// </remarks>
        public static FixedAngle Atan2(Fixed64 y, Fixed64 x) => new FixedAngle((int)((Atan2Q32(y.RawValue, x.RawValue) + 0x8000u) >> 16));

        /// <summary><c>atan2(y, x)</c> in radians, −π … π.</summary>
        public static Fixed64 Atan2Radians(Fixed64 y, Fixed64 x)
        {
            // Signed angle in 1/2^32 turns → radians: · 2π / 2^32, using round(2π · 2^16) = 411775 as the Q16 factor.
            long turns = unchecked((int)Atan2Q32(y.RawValue, x.RawValue));
            long product = turns * 411775;
            long raw = product >= 0 ? (product + (1L << 31)) >> 32 : -((-product + (1L << 31)) >> 32);
            return Fixed64.FromRaw(raw);
        }

        /// <summary>Integer square root (floor) of a non-negative 64-bit value.</summary>
        public static long IntegerSqrt(long value) => value <= 0 ? 0 : (long)WideMath.Sqrt((ulong)value);

        // Returns the angle in units of 1/2^32 turn (wrapping uint arithmetic).
        private static uint Atan2Q32(long y, long x)
        {
            if (x == 0 && y == 0)
            {
                return 0;
            }

            if (x == long.MinValue || y == long.MinValue)
            {
                // −long.MinValue does not exist; halving both keeps the direction.
                x >>= 1;
                y >>= 1;
            }

            uint angle = 0;
            if (x < 0)
            {
                // Rotate by half a turn into the right half-plane, where CORDIC converges.
                x = -x;
                y = -y;
                angle = 0x80000000u;
            }

            // Normalise so the larger magnitude is in [2^40, 2^41): enough precision, and the CORDIC gain (≈ 1.65)
            // plus the √2 diagonal stays far below 2^63.
            ulong largest = WideMath.Magnitude(x) | WideMath.Magnitude(y);
            int bits = 64 - WideMath.LeadingZeroCount(largest);
            if (bits > 41)
            {
                x >>= bits - 41;
                y >>= bits - 41;
            }
            else if (bits < 41)
            {
                x <<= 41 - bits;
                y <<= 41 - bits;
            }

            long z = 0;
            int[] table = TrigTables.CordicAngles;
            for (int i = 0; i < table.Length; i++)
            {
                long xShift = x >> i;
                long yShift = y >> i;
                if (y > 0)
                {
                    x += yShift;
                    y -= xShift;
                    z += table[i];
                }
                else
                {
                    x -= yShift;
                    y += xShift;
                    z -= table[i];
                }
            }

            return unchecked(angle + (uint)z);
        }
    }
}
