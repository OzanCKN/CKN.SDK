using System;

namespace CKN.Sdk.Game.Math
{
    /// <summary>An axis-aligned rectangle on the ground plane, defined by inclusive minimum and maximum corners.</summary>
    public readonly struct FixedRect : IEquatable<FixedRect>
    {
        /// <summary>Creates a rectangle from two opposite corners in any order.</summary>
        public FixedRect(FixedVector2 cornerA, FixedVector2 cornerB)
        {
            Min = FixedVector2.Min(cornerA, cornerB);
            Max = FixedVector2.Max(cornerA, cornerB);
        }

        /// <summary>The corner with the smallest coordinates.</summary>
        public FixedVector2 Min { get; }

        /// <summary>The corner with the largest coordinates.</summary>
        public FixedVector2 Max { get; }

        /// <summary>Width (X extent).</summary>
        public Fixed64 Width => Max.X - Min.X;

        /// <summary>Height (Y extent).</summary>
        public Fixed64 Height => Max.Y - Min.Y;

        /// <summary>Centre point.</summary>
        public FixedVector2 Center => new FixedVector2((Min.X + Max.X) / 2, (Min.Y + Max.Y) / 2);

        /// <summary>Equality.</summary>
        public static bool operator ==(FixedRect left, FixedRect right) => left.Equals(right);

        /// <summary>Inequality.</summary>
        public static bool operator !=(FixedRect left, FixedRect right) => !left.Equals(right);

        /// <summary>Creates a rectangle from a centre and half extents.</summary>
        public static FixedRect FromCenter(FixedVector2 center, Fixed64 halfWidth, Fixed64 halfHeight)
        {
            var extents = new FixedVector2(Fixed64.Abs(halfWidth), Fixed64.Abs(halfHeight));
            return new FixedRect(center - extents, center + extents);
        }

        /// <summary><see langword="true"/> when <paramref name="point"/> is inside or on the border.</summary>
        public bool Contains(FixedVector2 point) =>
            point.X >= Min.X && point.X <= Max.X && point.Y >= Min.Y && point.Y <= Max.Y;

        /// <summary><see langword="true"/> when the rectangles overlap or touch.</summary>
        public bool Intersects(FixedRect other) =>
            Min.X <= other.Max.X && other.Min.X <= Max.X && Min.Y <= other.Max.Y && other.Min.Y <= Max.Y;

        /// <summary>The nearest point inside the rectangle.</summary>
        public FixedVector2 ClampPoint(FixedVector2 point) =>
            new FixedVector2(Fixed64.Clamp(point.X, Min.X, Max.X), Fixed64.Clamp(point.Y, Min.Y, Max.Y));

        /// <summary>The rectangle grown by <paramref name="margin"/> on every side.</summary>
        public FixedRect Expand(Fixed64 margin)
        {
            var offset = new FixedVector2(margin, margin);
            return new FixedRect(Min - offset, Max + offset);
        }

        /// <inheritdoc />
        public bool Equals(FixedRect other) => Min == other.Min && Max == other.Max;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is FixedRect other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((((((Fixed64.HashRaw(Min.X.RawValue) * 397) ^ Fixed64.HashRaw(Min.Y.RawValue)) * 397) ^ Fixed64.HashRaw(Max.X.RawValue)) * 397) ^ Fixed64.HashRaw(Max.Y.RawValue));

        /// <inheritdoc />
        public override string ToString() => "[" + Min + " … " + Max + "]";
    }
}
