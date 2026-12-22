using System;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>A 64-bit simulation state hash taken after executing <see cref="Turn"/>.</summary>
    public readonly struct StateChecksum : IEquatable<StateChecksum>
    {
        /// <summary>Creates a checksum.</summary>
        public StateChecksum(int turn, ulong hash)
        {
            Turn = turn;
            Hash = hash;
        }

        /// <summary>Turn after which the hash was taken.</summary>
        public int Turn { get; }

        /// <summary>State hash.</summary>
        public ulong Hash { get; }

        /// <summary>Equality.</summary>
        public static bool operator ==(StateChecksum left, StateChecksum right) => left.Equals(right);

        /// <summary>Inequality.</summary>
        public static bool operator !=(StateChecksum left, StateChecksum right) => !left.Equals(right);

        /// <inheritdoc />
        public bool Equals(StateChecksum other) => Turn == other.Turn && Hash == other.Hash;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is StateChecksum other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked(Turn ^ (int)Hash ^ (int)(Hash >> 32));

        /// <inheritdoc />
        public override string ToString() => "turn " + Turn.ToString(System.Globalization.CultureInfo.InvariantCulture) + " hash 0x" + Hash.ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
    }
}
