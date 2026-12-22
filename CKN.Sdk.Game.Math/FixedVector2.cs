using System;

namespace CKN.Sdk.Game.Math
{
    /// <summary>A deterministic 2D vector of <see cref="Fixed64"/> components (ground plane: X east, Y north).</summary>
    /// <remarks>
    /// <see cref="Length"/>, <see cref="Distance"/> and <see cref="IsWithinDistance"/> use 128-bit intermediates and are
    /// exact for every input. <see cref="LengthSquared"/>, <see cref="Dot"/> and <see cref="Cross"/> return
    /// <see cref="Fixed64"/> and are valid while the result fits (about 11,800 km for a squared length).
    /// </remarks>
    public readonly struct FixedVector2 : IEquatable<FixedVector2>
    {
        /// <summary>Creates a vector.</summary>
        public FixedVector2(Fixed64 x, Fixed64 y)
        {
            X = x;
            Y = y;
        }

        /// <summary>(0, 0).</summary>
        public static FixedVector2 Zero => default;

        /// <summary>(1, 0).</summary>
        public static FixedVector2 UnitX => new FixedVector2(Fixed64.One, Fixed64.Zero);

        /// <summary>(0, 1).</summary>
        public static FixedVector2 UnitY => new FixedVector2(Fixed64.Zero, Fixed64.One);

        /// <summary>X component.</summary>
        public Fixed64 X { get; }

        /// <summary>Y component.</summary>
        public Fixed64 Y { get; }

        /// <summary>Squared length (see the remarks on the type for the valid range).</summary>
        public Fixed64 LengthSquared => (X * X) + (Y * Y);

        /// <summary>Length, rounded to the nearest Q48.16 value; exact for every input.</summary>
        public Fixed64 Length => Fixed64.FromRaw(LengthRaw(X.RawValue, Y.RawValue));

        /// <summary>Adds vectors.</summary>
        public static FixedVector2 operator +(FixedVector2 left, FixedVector2 right) => new FixedVector2(left.X + right.X, left.Y + right.Y);

        /// <summary>Subtracts vectors.</summary>
        public static FixedVector2 operator -(FixedVector2 left, FixedVector2 right) => new FixedVector2(left.X - right.X, left.Y - right.Y);

        /// <summary>Negates.</summary>
        public static FixedVector2 operator -(FixedVector2 value) => new FixedVector2(-value.X, -value.Y);

        /// <summary>Scales by a scalar.</summary>
        public static FixedVector2 operator *(FixedVector2 vector, Fixed64 scale) => new FixedVector2(vector.X * scale, vector.Y * scale);

        /// <summary>Scales by a scalar.</summary>
        public static FixedVector2 operator *(Fixed64 scale, FixedVector2 vector) => new FixedVector2(vector.X * scale, vector.Y * scale);

        /// <summary>Scales by an integer exactly.</summary>
        public static FixedVector2 operator *(FixedVector2 vector, int scale) => new FixedVector2(vector.X * scale, vector.Y * scale);

        /// <summary>Divides by a scalar.</summary>
        /// <exception cref="DivideByZeroException"><paramref name="divisor"/> is zero.</exception>
        public static FixedVector2 operator /(FixedVector2 vector, Fixed64 divisor) => new FixedVector2(vector.X / divisor, vector.Y / divisor);

        /// <summary>Divides by an integer.</summary>
        /// <exception cref="DivideByZeroException"><paramref name="divisor"/> is zero.</exception>
        public static FixedVector2 operator /(FixedVector2 vector, int divisor) => new FixedVector2(vector.X / divisor, vector.Y / divisor);

        /// <summary>Equality.</summary>
        public static bool operator ==(FixedVector2 left, FixedVector2 right) => left.Equals(right);

        /// <summary>Inequality.</summary>
        public static bool operator !=(FixedVector2 left, FixedVector2 right) => !left.Equals(right);

        /// <summary>Dot product.</summary>
        public static Fixed64 Dot(FixedVector2 left, FixedVector2 right) => (left.X * right.X) + (left.Y * right.Y);

        /// <summary>2D cross product (z component of the 3D cross product): positive when <paramref name="right"/> is counter-clockwise from <paramref name="left"/>.</summary>
        public static Fixed64 Cross(FixedVector2 left, FixedVector2 right) => (left.X * right.Y) - (left.Y * right.X);

        /// <summary>Squared distance (see the remarks on the type for the valid range).</summary>
        public static Fixed64 DistanceSquared(FixedVector2 a, FixedVector2 b) => (a - b).LengthSquared;

        /// <summary>Distance, exact for every input.</summary>
        public static Fixed64 Distance(FixedVector2 a, FixedVector2 b) => (a - b).Length;

        /// <summary>
        /// <see langword="true"/> when the distance between <paramref name="a"/> and <paramref name="b"/> is at most
        /// <paramref name="range"/>. Compares squared values in 128 bits: no square root and no overflow, ever.
        /// </summary>
        public static bool IsWithinDistance(FixedVector2 a, FixedVector2 b, Fixed64 range)
        {
            if (range.RawValue < 0)
            {
                return false;
            }

            long dx = unchecked(a.X.RawValue - b.X.RawValue);
            long dy = unchecked(a.Y.RawValue - b.Y.RawValue);
            ulong sumHigh = WideMath.MultiplyHigh(WideMath.Magnitude(dx), WideMath.Magnitude(dx), out ulong sumLow);
            ulong yHigh = WideMath.MultiplyHigh(WideMath.Magnitude(dy), WideMath.Magnitude(dy), out ulong yLow);
            WideMath.Add(ref sumHigh, ref sumLow, yHigh, yLow);
            if (sumHigh < yHigh)
            {
                return false; // the sum exceeded 2^128: certainly farther than any representable range
            }

            ulong rangeHigh = WideMath.MultiplyHigh((ulong)range.RawValue, (ulong)range.RawValue, out ulong rangeLow);
            return sumHigh < rangeHigh || (sumHigh == rangeHigh && sumLow <= rangeLow);
        }

        /// <summary>Linear interpolation; <paramref name="t"/> is not clamped.</summary>
        public static FixedVector2 Lerp(FixedVector2 a, FixedVector2 b, Fixed64 t) => new FixedVector2(Fixed64.Lerp(a.X, b.X, t), Fixed64.Lerp(a.Y, b.Y, t));

        /// <summary>Moves from <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxDistance"/>.</summary>
        public static FixedVector2 MoveTowards(FixedVector2 current, FixedVector2 target, Fixed64 maxDistance)
        {
            FixedVector2 delta = target - current;
            Fixed64 distance = delta.Length;
            if (distance <= maxDistance || distance.IsZero)
            {
                return target;
            }

            // delta · maxDistance / distance with one rounding step (128-bit intermediate); maxDistance < distance keeps
            // every component inside the range of delta.
            return new FixedVector2(
                current.X + Fixed64.MultiplyDivide(delta.X, maxDistance.RawValue, distance.RawValue),
                current.Y + Fixed64.MultiplyDivide(delta.Y, maxDistance.RawValue, distance.RawValue));
        }

        /// <summary>Unit vector for <paramref name="angle"/> (counter-clockwise from +X).</summary>
        public static FixedVector2 FromAngle(FixedAngle angle) => new FixedVector2(FixedMath.Cos(angle), FixedMath.Sin(angle));

        /// <summary>Vector of length <paramref name="length"/> in direction <paramref name="angle"/>.</summary>
        public static FixedVector2 FromAngle(FixedAngle angle, Fixed64 length) => FromAngle(angle) * length;

        /// <summary>Component-wise minimum.</summary>
        public static FixedVector2 Min(FixedVector2 a, FixedVector2 b) => new FixedVector2(Fixed64.Min(a.X, b.X), Fixed64.Min(a.Y, b.Y));

        /// <summary>Component-wise maximum.</summary>
        public static FixedVector2 Max(FixedVector2 a, FixedVector2 b) => new FixedVector2(Fixed64.Max(a.X, b.X), Fixed64.Max(a.Y, b.Y));

        /// <summary>The unit vector in the same direction, or <see cref="Zero"/> for the zero vector.</summary>
        public FixedVector2 Normalized()
        {
            Fixed64 length = Length;
            return length.IsZero ? Zero : new FixedVector2(X / length, Y / length);
        }

        /// <summary>The vector shortened to at most <paramref name="maxLength"/>.</summary>
        public FixedVector2 ClampLength(Fixed64 maxLength)
        {
            Fixed64 length = Length;
            if (length <= maxLength || length.IsZero)
            {
                return this;
            }

            return this * (maxLength / length);
        }

        /// <summary>The vector rotated counter-clockwise by <paramref name="angle"/>.</summary>
        public FixedVector2 Rotate(FixedAngle angle)
        {
            Fixed64 cos = FixedMath.Cos(angle);
            Fixed64 sin = FixedMath.Sin(angle);
            return new FixedVector2((X * cos) - (Y * sin), (X * sin) + (Y * cos));
        }

        /// <summary>The vector rotated by a quarter turn counter-clockwise (exact).</summary>
        public FixedVector2 PerpendicularLeft() => new FixedVector2(-Y, X);

        /// <summary>The vector rotated by a quarter turn clockwise (exact).</summary>
        public FixedVector2 PerpendicularRight() => new FixedVector2(Y, -X);

        /// <summary>Direction of the vector; <see cref="FixedAngle.Zero"/> for the zero vector.</summary>
        public FixedAngle ToAngle() => FixedMath.Atan2(Y, X);

        /// <inheritdoc />
        public bool Equals(FixedVector2 other) => X == other.X && Y == other.Y;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is FixedVector2 other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((Fixed64.HashRaw(X.RawValue) * 397) ^ Fixed64.HashRaw(Y.RawValue));

        /// <inheritdoc />
        public override string ToString() => "(" + X.ToString(4) + ", " + Y.ToString(4) + ")";

        internal static long LengthRaw(long x, long y)
        {
            ulong ax = WideMath.Magnitude(x);
            ulong ay = WideMath.Magnitude(y);
            if (ax < (1ul << 31) && ay < (1ul << 31))
            {
                return (long)WideMath.SqrtRounded((ax * ax) + (ay * ay));
            }

            ulong high = WideMath.MultiplyHigh(ax, ax, out ulong low);
            ulong yHigh = WideMath.MultiplyHigh(ay, ay, out ulong yLow);
            WideMath.Add(ref high, ref low, yHigh, yLow);
            ulong root = high < yHigh ? ulong.MaxValue : WideMath.SqrtRounded(high, low);
            return root > long.MaxValue ? long.MaxValue : (long)root;
        }
    }
}
