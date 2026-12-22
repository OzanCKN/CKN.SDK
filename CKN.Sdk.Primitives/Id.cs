using System;
using System.Globalization;

namespace CKN.Sdk.Primitives
{
    /// <summary>
    /// A strongly typed 32-bit identifier. The tag type only exists at compile time, so a unit ID cannot be passed where
    /// a weapon ID is expected even though both are integers.
    /// </summary>
    /// <typeparam name="TTag">Marker type that names the kind of identifier, for example <c>struct UnitTypeTag { }</c>.</typeparam>
    /// <remarks>
    /// By convention the value 0 means "no identifier" (<see cref="IsNone"/>), which makes <c>default</c> safe. Ordering is
    /// by numeric value, which gives a total, runtime-independent order for deterministic iteration (DET-05).
    /// </remarks>
    public readonly struct Id<TTag> : IEquatable<Id<TTag>>, IComparable<Id<TTag>>
    {
        /// <summary>Creates an identifier.</summary>
        public Id(int value)
        {
            Value = value;
        }

        /// <summary>The numeric value.</summary>
        public int Value { get; }

        /// <summary><see langword="true"/> when the value is 0 ("no identifier").</summary>
        public bool IsNone => Value == 0;

        /// <summary>Equality by value.</summary>
        public static bool operator ==(Id<TTag> left, Id<TTag> right) => left.Value == right.Value;

        /// <summary>Inequality by value.</summary>
        public static bool operator !=(Id<TTag> left, Id<TTag> right) => left.Value != right.Value;

        /// <summary>Ordering by value.</summary>
        public static bool operator <(Id<TTag> left, Id<TTag> right) => left.Value < right.Value;

        /// <summary>Ordering by value.</summary>
        public static bool operator >(Id<TTag> left, Id<TTag> right) => left.Value > right.Value;

        /// <summary>Ordering by value.</summary>
        public static bool operator <=(Id<TTag> left, Id<TTag> right) => left.Value <= right.Value;

        /// <summary>Ordering by value.</summary>
        public static bool operator >=(Id<TTag> left, Id<TTag> right) => left.Value >= right.Value;

        /// <inheritdoc />
        public int CompareTo(Id<TTag> other) => Value.CompareTo(other.Value);

        /// <inheritdoc />
        public bool Equals(Id<TTag> other) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is Id<TTag> other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Value;

        /// <inheritdoc />
        public override string ToString() => "#" + Value.ToString(CultureInfo.InvariantCulture);
    }
}
