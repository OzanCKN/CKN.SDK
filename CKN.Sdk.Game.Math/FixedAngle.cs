using System;
using System.Globalization;

namespace CKN.Sdk.Game.Math
{
    /// <summary>
    /// A direction as a binary angle: 65536 units per full turn, counter-clockwise from the positive X axis.
    /// Addition wraps around naturally, so there are no ±π discontinuities to handle and no drift.
    /// </summary>
    /// <remarks>Resolution 360°/65536 ≈ 0.0055°. Sine and cosine come from an integer lookup table (DET-02).</remarks>
    public readonly struct FixedAngle : IEquatable<FixedAngle>, IComparable<FixedAngle>
    {
        /// <summary>Units in one full turn.</summary>
        public const int UnitsPerTurn = 65536;

        // round(2π · 2^32), for exact unit → radian conversion.
        private const long TwoPiQ32 = 26986075409;

        // round(1 / (2π) · 2^32), for radian → unit conversion.
        private const long InverseTwoPiQ32 = 683565276;

        private readonly ushort _units;

        /// <summary>Creates an angle; values outside 0 … 65535 wrap around.</summary>
        public FixedAngle(int units)
        {
            _units = unchecked((ushort)units);
        }

        /// <summary>0 (positive X axis).</summary>
        public static FixedAngle Zero => default;

        /// <summary>A quarter turn (90°, positive Y axis).</summary>
        public static FixedAngle QuarterTurn => new FixedAngle(16384);

        /// <summary>A half turn (180°).</summary>
        public static FixedAngle HalfTurn => new FixedAngle(32768);

        /// <summary>Three quarter turns (270°).</summary>
        public static FixedAngle ThreeQuarterTurn => new FixedAngle(49152);

        /// <summary>The angle in units, 0 … 65535.</summary>
        public int Units => _units;

        /// <summary>The angle in units as a signed value, −32768 … 32767.</summary>
        public int SignedUnits => unchecked((short)_units);

        /// <summary>Adds angles (wraps).</summary>
        public static FixedAngle operator +(FixedAngle left, FixedAngle right) => new FixedAngle(left._units + right._units);

        /// <summary>Subtracts angles (wraps).</summary>
        public static FixedAngle operator -(FixedAngle left, FixedAngle right) => new FixedAngle(left._units - right._units);

        /// <summary>The opposite rotation.</summary>
        public static FixedAngle operator -(FixedAngle value) => new FixedAngle(-value._units);

        /// <summary>Equality.</summary>
        public static bool operator ==(FixedAngle left, FixedAngle right) => left._units == right._units;

        /// <summary>Inequality.</summary>
        public static bool operator !=(FixedAngle left, FixedAngle right) => left._units != right._units;

        /// <summary>Compares units (0 … 65535); not a "shortest rotation" comparison.</summary>
        public static bool operator <(FixedAngle left, FixedAngle right) => left._units < right._units;

        /// <summary>Compares units (0 … 65535).</summary>
        public static bool operator >(FixedAngle left, FixedAngle right) => left._units > right._units;

        /// <summary>Compares units (0 … 65535).</summary>
        public static bool operator <=(FixedAngle left, FixedAngle right) => left._units <= right._units;

        /// <summary>Compares units (0 … 65535).</summary>
        public static bool operator >=(FixedAngle left, FixedAngle right) => left._units >= right._units;

        /// <summary>Creates an angle from whole degrees (rounded to the nearest unit).</summary>
        public static FixedAngle FromDegrees(int degrees)
        {
            long units = (long)degrees * UnitsPerTurn;
            long rounded = units >= 0 ? (units + 180) / 360 : -((-units + 180) / 360);
            return new FixedAngle(unchecked((int)rounded));
        }

        /// <summary>Creates an angle from fixed-point degrees (rounded to the nearest unit).</summary>
        public static FixedAngle FromDegrees(Fixed64 degrees)
        {
            Fixed64 units = Fixed64.MultiplyDivide(degrees, UnitsPerTurn, 360);
            return new FixedAngle(unchecked((int)Fixed64.Round(units).FloorToLong()));
        }

        /// <summary>Creates an angle from fixed-point radians (rounded to the nearest unit).</summary>
        public static FixedAngle FromRadians(Fixed64 radians)
        {
            // units = radians / (2π) · 65536 = raw · (1 / 2π) (raw has 16 fractional bits, units have none).
            long high = WideMath.MultiplySigned(radians.RawValue, InverseTwoPiQ32, out ulong low);
            ulong high64 = unchecked((ulong)high);
            WideMath.Add(ref high64, ref low, 0, 1ul << 31);
            ulong units = (low >> 32) | (high64 << 32);
            return new FixedAngle(unchecked((int)units));
        }

        /// <summary>Shortest signed rotation from <paramref name="from"/> to <paramref name="to"/>, in −32768 … 32767 units.</summary>
        public static int DeltaUnits(FixedAngle from, FixedAngle to) => unchecked((short)(to._units - from._units));

        /// <summary>Rotates toward <paramref name="target"/> by at most <paramref name="maxUnits"/> along the shorter way.</summary>
        public FixedAngle RotateTowards(FixedAngle target, int maxUnits)
        {
            if (maxUnits <= 0)
            {
                return this;
            }

            int delta = DeltaUnits(this, target);
            if (delta > maxUnits)
            {
                delta = maxUnits;
            }
            else if (delta < -maxUnits)
            {
                delta = -maxUnits;
            }

            return new FixedAngle(_units + delta);
        }

        /// <summary>The angle in radians, 0 … 2π (rounded to Q48.16).</summary>
        public Fixed64 ToRadians() => Fixed64.FromRaw(((_units * TwoPiQ32) + (1L << 31)) >> 32);

        /// <summary>The angle in radians, −π … π (rounded to Q48.16).</summary>
        public Fixed64 ToSignedRadians()
        {
            long units = SignedUnits;
            long product = units * TwoPiQ32;
            long raw = product >= 0 ? (product + (1L << 31)) >> 32 : -((-product + (1L << 31)) >> 32);
            return Fixed64.FromRaw(raw);
        }

        /// <summary>The angle in degrees, 0 … 360 (rounded to Q48.16).</summary>
        public Fixed64 ToDegrees() => Fixed64.FromFraction((long)_units * 360, UnitsPerTurn);

        /// <summary>Sine of the angle.</summary>
        public Fixed64 Sin() => FixedMath.Sin(this);

        /// <summary>Cosine of the angle.</summary>
        public Fixed64 Cos() => FixedMath.Cos(this);

        /// <inheritdoc />
        public int CompareTo(FixedAngle other) => _units.CompareTo(other._units);

        /// <inheritdoc />
        public bool Equals(FixedAngle other) => _units == other._units;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is FixedAngle other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => _units;

        /// <inheritdoc />
        public override string ToString() => _units.ToString(CultureInfo.InvariantCulture) + "/65536";
    }
}
