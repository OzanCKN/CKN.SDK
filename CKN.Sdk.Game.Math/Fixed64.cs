using System;
using System.Globalization;
using System.Text;

namespace CKN.Sdk.Game.Math
{
    /// <summary>
    /// A deterministic signed fixed-point number in Q48.16 format: 48 integer bits and 16 fractional bits in a
    /// 64-bit integer. Range ±1.4·10^14, resolution 1/65536 ≈ 1.5·10^-5.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Why fixed point: lockstep networking, server re-simulation and replays need bit-identical results on every
    /// machine and runtime. Integer arithmetic guarantees that; floating point does not (DET-01).
    /// </para>
    /// <para>
    /// Why Q48.16 over Q32.32 (Sprint 8 benchmark, see the decision log): game values such as metres, hit points and
    /// seconds fit in 32 integer bits with room to spare, so the product of two raw values usually fits in 64 bits and
    /// multiplication takes a fast path without 128-bit work. Q32.32 always needs the 128-bit path. Q48.16 also leaves
    /// headroom for squared map distances: (20 km)² fits easily.
    /// </para>
    /// <para>
    /// Overflow: <c>+</c>, <c>-</c>, <c>*</c>, <c>/</c> and integer conversions wrap around like unchecked
    /// <see cref="long"/> arithmetic (two's complement). Wrapping is deterministic, so a mistake cannot desync, but the
    /// value is wrong; use <see cref="TryAdd"/>/<see cref="TryMultiply"/> where an overflow is possible. Division by zero
    /// throws <see cref="DivideByZeroException"/>. Multiplication and division round half away from zero.
    /// </para>
    /// </remarks>
    public readonly struct Fixed64 : IEquatable<Fixed64>, IComparable<Fixed64>
    {
        /// <summary>Number of fractional bits.</summary>
        public const int FractionalBits = 16;

        /// <summary>Raw value of 1.0.</summary>
        public const long RawOne = 1L << FractionalBits;

        /// <summary>Largest integer part that <see cref="FromInt(long)"/> accepts (2^47 − 1).</summary>
        public const long MaxInteger = (1L << 47) - 1;

        private const long RawHalf = RawOne >> 1;
        private const long FractionMask = RawOne - 1;

        private readonly long _raw;

        private Fixed64(long raw)
        {
            _raw = raw;
        }

        /// <summary>0.</summary>
        public static Fixed64 Zero => default;

        /// <summary>1.</summary>
        public static Fixed64 One => new Fixed64(RawOne);

        /// <summary>−1.</summary>
        public static Fixed64 MinusOne => new Fixed64(-RawOne);

        /// <summary>0.5.</summary>
        public static Fixed64 Half => new Fixed64(RawHalf);

        /// <summary>The smallest positive value, 1/65536.</summary>
        public static Fixed64 Epsilon => new Fixed64(1);

        /// <summary>The largest value.</summary>
        public static Fixed64 MaxValue => new Fixed64(long.MaxValue);

        /// <summary>The smallest (most negative) value.</summary>
        public static Fixed64 MinValue => new Fixed64(long.MinValue);

        /// <summary>π rounded to the nearest 1/65536 (raw 205887).</summary>
        public static Fixed64 Pi => new Fixed64(205887);

        /// <summary>2π rounded to the nearest 1/65536 (raw 411775).</summary>
        public static Fixed64 TwoPi => new Fixed64(411775);

        /// <summary>π/2 rounded to the nearest 1/65536 (raw 102944).</summary>
        public static Fixed64 HalfPi => new Fixed64(102944);

        /// <summary>The underlying Q48.16 integer.</summary>
        public long RawValue => _raw;

        /// <summary><see langword="true"/> when the value is negative.</summary>
        public bool IsNegative => _raw < 0;

        /// <summary><see langword="true"/> when the value is zero.</summary>
        public bool IsZero => _raw == 0;

        /// <summary>Converts an integer exactly.</summary>
        public static implicit operator Fixed64(int value) => new Fixed64((long)value << FractionalBits);

        /// <summary>Adds (wraps on overflow).</summary>
        public static Fixed64 operator +(Fixed64 left, Fixed64 right) => new Fixed64(unchecked(left._raw + right._raw));

        /// <summary>Subtracts (wraps on overflow).</summary>
        public static Fixed64 operator -(Fixed64 left, Fixed64 right) => new Fixed64(unchecked(left._raw - right._raw));

        /// <summary>Negates (wraps for <see cref="MinValue"/>).</summary>
        public static Fixed64 operator -(Fixed64 value) => new Fixed64(unchecked(-value._raw));

        /// <summary>Returns the value unchanged.</summary>
        public static Fixed64 operator +(Fixed64 value) => value;

        /// <summary>Multiplies, rounding half away from zero (wraps on overflow).</summary>
        public static Fixed64 operator *(Fixed64 left, Fixed64 right) => new Fixed64(MultiplyRaw(left._raw, right._raw));

        /// <summary>Multiplies by an integer exactly (wraps on overflow). Cheaper than a fixed-point multiplication.</summary>
        public static Fixed64 operator *(Fixed64 left, int right) => new Fixed64(unchecked(left._raw * right));

        /// <summary>Multiplies by an integer exactly (wraps on overflow).</summary>
        public static Fixed64 operator *(int left, Fixed64 right) => new Fixed64(unchecked(left * right._raw));

        /// <summary>Divides, rounding half away from zero (wraps when the quotient is out of range).</summary>
        /// <exception cref="DivideByZeroException"><paramref name="right"/> is zero.</exception>
        public static Fixed64 operator /(Fixed64 left, Fixed64 right) => new Fixed64(DivideRaw(left._raw, right._raw));

        /// <summary>Divides by an integer, rounding half away from zero.</summary>
        /// <exception cref="DivideByZeroException"><paramref name="right"/> is zero.</exception>
        public static Fixed64 operator /(Fixed64 left, int right) => new Fixed64(DivideRoundedRaw(left._raw, right));

        /// <summary>Remainder with the sign of the dividend (like <c>%</c> on integers); exact.</summary>
        /// <exception cref="DivideByZeroException"><paramref name="right"/> is zero.</exception>
        public static Fixed64 operator %(Fixed64 left, Fixed64 right)
        {
            if (right._raw == 0)
            {
                throw new DivideByZeroException();
            }

            // long.MinValue % -1 throws OverflowException on .NET; the mathematical result is 0.
            return right._raw == -1 ? Zero : new Fixed64(left._raw % right._raw);
        }

        /// <summary>Equality.</summary>
        public static bool operator ==(Fixed64 left, Fixed64 right) => left._raw == right._raw;

        /// <summary>Inequality.</summary>
        public static bool operator !=(Fixed64 left, Fixed64 right) => left._raw != right._raw;

        /// <summary>Less than.</summary>
        public static bool operator <(Fixed64 left, Fixed64 right) => left._raw < right._raw;

        /// <summary>Greater than.</summary>
        public static bool operator >(Fixed64 left, Fixed64 right) => left._raw > right._raw;

        /// <summary>Less than or equal.</summary>
        public static bool operator <=(Fixed64 left, Fixed64 right) => left._raw <= right._raw;

        /// <summary>Greater than or equal.</summary>
        public static bool operator >=(Fixed64 left, Fixed64 right) => left._raw >= right._raw;

        /// <summary>Creates a value from its raw Q48.16 representation.</summary>
        public static Fixed64 FromRaw(long raw) => new Fixed64(raw);

        /// <summary>Converts an integer exactly.</summary>
        /// <exception cref="ArgumentOutOfRangeException">|<paramref name="value"/>| is larger than <see cref="MaxInteger"/>.</exception>
        public static Fixed64 FromInt(long value)
        {
            if (value > MaxInteger || value < -MaxInteger - 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "Value is outside the Q48.16 range.");
            }

            return new Fixed64(value << FractionalBits);
        }

        /// <summary>Converts an integer exactly (same as the implicit conversion).</summary>
        public static Fixed64 FromInt(int value) => new Fixed64((long)value << FractionalBits);

        /// <summary>Returns <paramref name="numerator"/> / <paramref name="denominator"/> rounded half away from zero.</summary>
        /// <remarks>Exact: uses a 128-bit intermediate, so <c>FromFraction(1, 3)</c> is the nearest Q48.16 value to 1/3.</remarks>
        /// <exception cref="DivideByZeroException"><paramref name="denominator"/> is zero.</exception>
        public static Fixed64 FromFraction(long numerator, long denominator)
        {
            if (denominator == 0)
            {
                throw new DivideByZeroException();
            }

            bool negative = (numerator < 0) ^ (denominator < 0);
            ulong magnitude = WideMath.Magnitude(numerator);
            ulong divisor = WideMath.Magnitude(denominator);
            // (magnitude << 16) as a 128-bit value.
            ulong high = magnitude >> (64 - FractionalBits);
            ulong low = magnitude << FractionalBits;
            ulong quotient = DivideRounded128(high, low, divisor);
            return new Fixed64(ApplySign(quotient, negative));
        }

        /// <summary>
        /// Computes <paramref name="value"/> · <paramref name="multiplier"/> / <paramref name="divisor"/> with a single
        /// rounding (half away from zero) and a 128-bit intermediate, so the product cannot overflow on the way.
        /// </summary>
        /// <exception cref="DivideByZeroException"><paramref name="divisor"/> is zero.</exception>
        public static Fixed64 MultiplyDivide(Fixed64 value, long multiplier, long divisor)
        {
            if (divisor == 0)
            {
                throw new DivideByZeroException();
            }

            bool negative = (value._raw < 0) ^ (multiplier < 0) ^ (divisor < 0);
            ulong high = WideMath.MultiplyHigh(WideMath.Magnitude(value._raw), WideMath.Magnitude(multiplier), out ulong low);
            ulong quotient = DivideRounded128(high, low, WideMath.Magnitude(divisor));
            return new Fixed64(ApplySign(quotient, negative));
        }

        /// <summary>Adds and reports overflow instead of wrapping.</summary>
        /// <returns><see langword="false"/> when the exact sum is out of range.</returns>
        public static bool TryAdd(Fixed64 left, Fixed64 right, out Fixed64 result)
        {
            long sum = unchecked(left._raw + right._raw);
            // Overflow when both operands have the same sign and the sum has the other sign.
            bool overflow = ((left._raw ^ sum) & (right._raw ^ sum)) < 0;
            result = overflow ? Zero : new Fixed64(sum);
            return !overflow;
        }

        /// <summary>Multiplies and reports overflow instead of wrapping.</summary>
        /// <returns><see langword="false"/> when the rounded product is out of range.</returns>
        public static bool TryMultiply(Fixed64 left, Fixed64 right, out Fixed64 result)
        {
            bool negative = (left._raw < 0) ^ (right._raw < 0);
            ulong high = WideMath.MultiplyHigh(WideMath.Magnitude(left._raw), WideMath.Magnitude(right._raw), out ulong low);
            WideMath.Add(ref high, ref low, 0, (ulong)RawHalf);
            ulong shiftedLow = (low >> FractionalBits) | (high << (64 - FractionalBits));
            ulong shiftedHigh = high >> FractionalBits;
            ulong limit = negative ? 1ul << 63 : (1ul << 63) - 1;
            if (shiftedHigh != 0 || shiftedLow > limit)
            {
                result = Zero;
                return false;
            }

            result = new Fixed64(ApplySign(shiftedLow, negative));
            return true;
        }

        /// <summary>Absolute value (wraps for <see cref="MinValue"/>).</summary>
        public static Fixed64 Abs(Fixed64 value) => value._raw < 0 ? new Fixed64(unchecked(-value._raw)) : value;

        /// <summary>−1, 0 or 1.</summary>
        public static int Sign(Fixed64 value) => value._raw > 0 ? 1 : (value._raw < 0 ? -1 : 0);

        /// <summary>The smaller value.</summary>
        public static Fixed64 Min(Fixed64 left, Fixed64 right) => left._raw <= right._raw ? left : right;

        /// <summary>The larger value.</summary>
        public static Fixed64 Max(Fixed64 left, Fixed64 right) => left._raw >= right._raw ? left : right;

        /// <summary>Limits <paramref name="value"/> to [<paramref name="min"/>, <paramref name="max"/>].</summary>
        public static Fixed64 Clamp(Fixed64 value, Fixed64 min, Fixed64 max)
        {
            if (value._raw < min._raw)
            {
                return min;
            }

            return value._raw > max._raw ? max : value;
        }

        /// <summary>Limits <paramref name="value"/> to [0, 1].</summary>
        public static Fixed64 Clamp01(Fixed64 value) => Clamp(value, Zero, One);

        /// <summary>Largest integer value less than or equal to <paramref name="value"/>.</summary>
        public static Fixed64 Floor(Fixed64 value) => new Fixed64(value._raw & ~FractionMask);

        /// <summary>Smallest integer value greater than or equal to <paramref name="value"/> (wraps near <see cref="MaxValue"/>).</summary>
        public static Fixed64 Ceiling(Fixed64 value) => new Fixed64(unchecked(value._raw + FractionMask) & ~FractionMask);

        /// <summary>Rounds to the nearest integer value, halves away from zero.</summary>
        public static Fixed64 Round(Fixed64 value)
        {
            if (value._raw >= 0)
            {
                return new Fixed64(unchecked(value._raw + RawHalf) & ~FractionMask);
            }

            return new Fixed64(unchecked(-(unchecked(-value._raw + RawHalf) & ~FractionMask)));
        }

        /// <summary>Drops the fractional part (rounds toward zero).</summary>
        public static Fixed64 Truncate(Fixed64 value) => value._raw >= 0 ? Floor(value) : -Floor(-value);

        /// <summary>Linear interpolation <c>a + (b − a)·t</c>; <paramref name="t"/> is not clamped.</summary>
        public static Fixed64 Lerp(Fixed64 a, Fixed64 b, Fixed64 t) => a + ((b - a) * t);

        /// <summary>Parses an invariant decimal string such as <c>-12.375</c> exactly (round half away from zero).</summary>
        /// <exception cref="FormatException">The text is not a valid number.</exception>
        /// <exception cref="ArgumentNullException"><paramref name="text"/> is null.</exception>
        public static Fixed64 Parse(string text)
        {
            if (text is null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            if (!TryParse(text.AsSpan(), out Fixed64 value))
            {
                throw new FormatException("Not a valid fixed-point number: '" + text + "'.");
            }

            return value;
        }

        /// <summary>
        /// Parses an invariant decimal: optional sign, digits, optional point and up to 18 fractional digits. No
        /// whitespace, exponent, thousands separator or culture-specific characters (DET-11). The conversion is exact
        /// and rounds half away from zero.
        /// </summary>
        public static bool TryParse(ReadOnlySpan<char> text, out Fixed64 value)
        {
            value = Zero;
            int index = 0;
            bool negative = false;
            if (index < text.Length && (text[index] == '-' || text[index] == '+'))
            {
                negative = text[index] == '-';
                index++;
            }

            long integerPart = 0;
            int integerDigits = 0;
            while (index < text.Length && text[index] >= '0' && text[index] <= '9')
            {
                integerPart = (integerPart * 10) + (text[index] - '0');
                integerDigits++;
                index++;
                if (integerPart > MaxInteger + 1)
                {
                    return false;
                }
            }

            long fraction = 0;
            long scale = 1;
            int fractionDigits = 0;
            if (index < text.Length && text[index] == '.')
            {
                index++;
                while (index < text.Length && text[index] >= '0' && text[index] <= '9')
                {
                    if (fractionDigits == 18)
                    {
                        return false;
                    }

                    fraction = (fraction * 10) + (text[index] - '0');
                    scale *= 10;
                    fractionDigits++;
                    index++;
                }

                if (fractionDigits == 0)
                {
                    return false;
                }
            }

            if (index != text.Length || integerDigits + fractionDigits == 0)
            {
                return false;
            }

            // raw = integerPart · 2^16 + round(fraction · 2^16 / scale); the rounding can carry into the integer part.
            ulong fractionHigh = WideMath.MultiplyHigh((ulong)fraction, (ulong)RawOne, out ulong fractionLow);
            ulong fractionRaw = DivideRounded128(fractionHigh, fractionLow, (ulong)scale);
            ulong magnitude = ((ulong)integerPart << FractionalBits) + fractionRaw;
            ulong limit = negative ? 1ul << 63 : (1ul << 63) - 1;
            if (magnitude > limit)
            {
                return false;
            }

            value = new Fixed64(ApplySign(magnitude, negative));
            return true;
        }

        /// <summary>Integer part, rounded toward negative infinity (wraps outside the <see cref="int"/> range).</summary>
        public int FloorToInt() => unchecked((int)(_raw >> FractionalBits));

        /// <summary>Integer part, rounded toward positive infinity (wraps outside the <see cref="int"/> range).</summary>
        public int CeilingToInt() => unchecked((int)(unchecked(_raw + FractionMask) >> FractionalBits));

        /// <summary>Nearest integer, halves away from zero (wraps outside the <see cref="int"/> range).</summary>
        public int RoundToInt() => unchecked((int)(Round(this)._raw >> FractionalBits));

        /// <summary>Integer part, rounded toward zero (wraps outside the <see cref="int"/> range).</summary>
        public int TruncateToInt() => unchecked((int)(Truncate(this)._raw >> FractionalBits));

        /// <summary>Integer part as a 64-bit value, rounded toward negative infinity.</summary>
        public long FloorToLong() => _raw >> FractionalBits;

        /// <inheritdoc />
        public int CompareTo(Fixed64 other) => _raw.CompareTo(other._raw);

        /// <inheritdoc />
        public bool Equals(Fixed64 other) => _raw == other._raw;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Fixed64 other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => HashRaw(_raw);

        /// <summary>Folds a raw value into 32 bits; used by the vector types so no virtual GetHashCode call is needed.</summary>
        internal static int HashRaw(long raw) => unchecked((int)raw ^ (int)(raw >> 32));

        /// <summary>The exact decimal value, for example <c>0.5</c> or <c>-3.0000152587890625</c> (invariant culture).</summary>
        public override string ToString()
        {
            var builder = new StringBuilder(32);
            ulong magnitude = WideMath.Magnitude(_raw);
            if (_raw < 0)
            {
                builder.Append('-');
            }

            builder.Append((magnitude >> FractionalBits).ToString(CultureInfo.InvariantCulture));
            ulong fraction = magnitude & FractionMask;
            if (fraction != 0)
            {
                builder.Append('.');
                // Each step multiplies by 10 and emits the integer digit; 1/2^16 needs at most 16 digits and ends exactly.
                while (fraction != 0)
                {
                    fraction *= 10;
                    builder.Append((char)('0' + (int)(fraction >> FractionalBits)));
                    fraction &= FractionMask;
                }
            }

            return builder.ToString();
        }

        /// <summary>The value rounded to <paramref name="decimals"/> decimal places (invariant culture).</summary>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="decimals"/> is not between 0 and 16.</exception>
        public string ToString(int decimals)
        {
            if (decimals < 0 || decimals > 16)
            {
                throw new ArgumentOutOfRangeException(nameof(decimals), decimals, "Use 0 to 16 decimal places.");
            }

            ulong magnitude = WideMath.Magnitude(_raw);
            ulong integerPart = magnitude >> FractionalBits;
            ulong scale = 1;
            for (int i = 0; i < decimals; i++)
            {
                scale *= 10;
            }

            // Round only the fraction: round(fraction · 10^decimals / 2^16) needs at most 81 bits, unlike the whole value.
            ulong high = WideMath.MultiplyHigh(magnitude & FractionMask, scale, out ulong low);
            ulong fractionDigits = DivideRounded128(high, low, (ulong)RawOne);
            if (fractionDigits == scale)
            {
                integerPart++;
                fractionDigits = 0;
            }

            string text = integerPart.ToString(CultureInfo.InvariantCulture);
            if (decimals > 0)
            {
                text += "." + fractionDigits.ToString(CultureInfo.InvariantCulture).PadLeft(decimals, '0');
            }

            return _raw < 0 && (integerPart != 0 || fractionDigits != 0) ? "-" + text : text;
        }

        internal static long MultiplyRaw(long left, long right)
        {
            // Fast path: both operands fit in 32 bits (|value| < 32768), so the 64-bit product cannot overflow.
            if (left == unchecked((int)left) && right == unchecked((int)right))
            {
                long product = left * right;
                return product >= 0
                    ? (product + RawHalf) >> FractionalBits
                    : -((-product + RawHalf) >> FractionalBits);
            }

            bool negative = (left < 0) ^ (right < 0);
            ulong high = WideMath.MultiplyHigh(WideMath.Magnitude(left), WideMath.Magnitude(right), out ulong low);
            WideMath.Add(ref high, ref low, 0, (ulong)RawHalf);
            ulong shifted = (low >> FractionalBits) | (high << (64 - FractionalBits));
            return ApplySign(shifted, negative);
        }

        internal static long DivideRaw(long left, long right)
        {
            if (right == 0)
            {
                throw new DivideByZeroException();
            }

            bool negative = (left < 0) ^ (right < 0);
            ulong dividend = WideMath.Magnitude(left);
            ulong divisor = WideMath.Magnitude(right);

            ulong quotient;
            if (dividend < (1ul << 47))
            {
                // Fast path: dividend << 16 still fits in 63 bits.
                ulong numerator = dividend << FractionalBits;
                quotient = numerator / divisor;
                ulong remainder = numerator - (quotient * divisor);
                if (remainder >= divisor - remainder)
                {
                    quotient++;
                }
            }
            else
            {
                ulong high = dividend >> (64 - FractionalBits);
                ulong low = dividend << FractionalBits;
                quotient = DivideRounded128(high, low, divisor);
            }

            return ApplySign(quotient, negative);
        }

        private static long DivideRoundedRaw(long raw, int divisor)
        {
            if (divisor == 0)
            {
                throw new DivideByZeroException();
            }

            bool negative = (raw < 0) ^ (divisor < 0);
            ulong dividend = WideMath.Magnitude(raw);
            ulong magnitude = WideMath.Magnitude(divisor);
            ulong quotient = dividend / magnitude;
            ulong remainder = dividend - (quotient * magnitude);
            if (remainder >= magnitude - remainder)
            {
                quotient++;
            }

            return ApplySign(quotient, negative);
        }

        /// <summary>Divides an unsigned 128-bit value, rounding half up; keeps the low 64 bits of the quotient (wraps).</summary>
        private static ulong DivideRounded128(ulong high, ulong low, ulong divisor)
        {
            // Reducing the high word keeps Divide's precondition (high < divisor); the modulo is skipped in the common case,
            // and Divide itself takes a single hardware division when the high word is zero.
            ulong quotient = WideMath.Divide(high < divisor ? high : high % divisor, low, divisor, out ulong remainder);
            if (remainder >= divisor - remainder)
            {
                quotient = unchecked(quotient + 1);
            }

            return quotient;
        }

        private static long ApplySign(ulong magnitude, bool negative) =>
            negative ? unchecked(-(long)magnitude) : unchecked((long)magnitude);
    }
}
