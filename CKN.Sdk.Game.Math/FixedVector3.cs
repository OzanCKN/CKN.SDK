using System;

namespace CKN.Sdk.Game.Math
{
    /// <summary>A deterministic 3D vector of <see cref="Fixed64"/> components (X east, Y north, Z up).</summary>
    /// <remarks>Used for heights and ballistic paths; ground movement uses <see cref="FixedVector2"/>.</remarks>
    public readonly struct FixedVector3 : IEquatable<FixedVector3>
    {
        /// <summary>Creates a vector.</summary>
        public FixedVector3(Fixed64 x, Fixed64 y, Fixed64 z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>Creates a vector from a ground position and a height.</summary>
        public FixedVector3(FixedVector2 ground, Fixed64 z)
        {
            X = ground.X;
            Y = ground.Y;
            Z = z;
        }

        /// <summary>(0, 0, 0).</summary>
        public static FixedVector3 Zero => default;

        /// <summary>X component.</summary>
        public Fixed64 X { get; }

        /// <summary>Y component.</summary>
        public Fixed64 Y { get; }

        /// <summary>Z component (height).</summary>
        public Fixed64 Z { get; }

        /// <summary>The ground-plane part (X, Y).</summary>
        public FixedVector2 Ground => new FixedVector2(X, Y);

        /// <summary>Squared length (valid while the result fits in <see cref="Fixed64"/>).</summary>
        public Fixed64 LengthSquared => (X * X) + (Y * Y) + (Z * Z);

        /// <summary>Length, rounded to the nearest Q48.16 value; exact for every input.</summary>
        public Fixed64 Length
        {
            get
            {
                ulong ax = WideMath.Magnitude(X.RawValue);
                ulong ay = WideMath.Magnitude(Y.RawValue);
                ulong az = WideMath.Magnitude(Z.RawValue);
                if ((ax | ay | az) < (1ul << 31))
                {
                    // Fast path for every in-world vector (|component| < 32768): each square is below 2^62, so the sum
                    // (below 3 · 2^62) fits in 64 bits and the 128-bit route is unnecessary.
                    return Fixed64.FromRaw((long)WideMath.SqrtRounded((ax * ax) + (ay * ay) + (az * az)));
                }

                ulong high = WideMath.MultiplyHigh(ax, ax, out ulong low);
                ulong yHigh = WideMath.MultiplyHigh(ay, ay, out ulong yLow);
                ulong zHigh = WideMath.MultiplyHigh(az, az, out ulong zLow);
                ulong before = high;
                WideMath.Add(ref high, ref low, yHigh, yLow);
                bool overflow = high < before;
                before = high;
                WideMath.Add(ref high, ref low, zHigh, zLow);
                overflow |= high < before;
                ulong root = overflow ? ulong.MaxValue : WideMath.SqrtRounded(high, low);
                return Fixed64.FromRaw(root > long.MaxValue ? long.MaxValue : (long)root);
            }
        }

        /// <summary>Adds vectors.</summary>
        public static FixedVector3 operator +(FixedVector3 left, FixedVector3 right) => new FixedVector3(left.X + right.X, left.Y + right.Y, left.Z + right.Z);

        /// <summary>Subtracts vectors.</summary>
        public static FixedVector3 operator -(FixedVector3 left, FixedVector3 right) => new FixedVector3(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

        /// <summary>Negates.</summary>
        public static FixedVector3 operator -(FixedVector3 value) => new FixedVector3(-value.X, -value.Y, -value.Z);

        /// <summary>Scales by a scalar.</summary>
        public static FixedVector3 operator *(FixedVector3 vector, Fixed64 scale) => new FixedVector3(vector.X * scale, vector.Y * scale, vector.Z * scale);

        /// <summary>Scales by a scalar.</summary>
        public static FixedVector3 operator *(Fixed64 scale, FixedVector3 vector) => new FixedVector3(vector.X * scale, vector.Y * scale, vector.Z * scale);

        /// <summary>Divides by a scalar.</summary>
        /// <exception cref="DivideByZeroException"><paramref name="divisor"/> is zero.</exception>
        public static FixedVector3 operator /(FixedVector3 vector, Fixed64 divisor) => new FixedVector3(vector.X / divisor, vector.Y / divisor, vector.Z / divisor);

        /// <summary>Equality.</summary>
        public static bool operator ==(FixedVector3 left, FixedVector3 right) => left.Equals(right);

        /// <summary>Inequality.</summary>
        public static bool operator !=(FixedVector3 left, FixedVector3 right) => !left.Equals(right);

        /// <summary>Dot product.</summary>
        public static Fixed64 Dot(FixedVector3 left, FixedVector3 right) => (left.X * right.X) + (left.Y * right.Y) + (left.Z * right.Z);

        /// <summary>Cross product.</summary>
        public static FixedVector3 Cross(FixedVector3 left, FixedVector3 right) => new FixedVector3(
            (left.Y * right.Z) - (left.Z * right.Y),
            (left.Z * right.X) - (left.X * right.Z),
            (left.X * right.Y) - (left.Y * right.X));

        /// <summary>Linear interpolation; <paramref name="t"/> is not clamped.</summary>
        public static FixedVector3 Lerp(FixedVector3 a, FixedVector3 b, Fixed64 t) =>
            new FixedVector3(Fixed64.Lerp(a.X, b.X, t), Fixed64.Lerp(a.Y, b.Y, t), Fixed64.Lerp(a.Z, b.Z, t));

        /// <summary>Distance, exact for every input.</summary>
        public static Fixed64 Distance(FixedVector3 a, FixedVector3 b) => (a - b).Length;

        /// <summary>The unit vector in the same direction, or <see cref="Zero"/> for the zero vector.</summary>
        public FixedVector3 Normalized()
        {
            Fixed64 length = Length;
            return length.IsZero ? Zero : this / length;
        }

        /// <inheritdoc />
        public bool Equals(FixedVector3 other) => X == other.X && Y == other.Y && Z == other.Z;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is FixedVector3 other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((((Fixed64.HashRaw(X.RawValue) * 397) ^ Fixed64.HashRaw(Y.RawValue)) * 397) ^ Fixed64.HashRaw(Z.RawValue));

        /// <inheritdoc />
        public override string ToString() => "(" + X.ToString(4) + ", " + Y.ToString(4) + ", " + Z.ToString(4) + ")";
    }
}
