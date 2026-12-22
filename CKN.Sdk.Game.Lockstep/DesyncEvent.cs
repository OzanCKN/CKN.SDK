using System;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>A client whose state hash disagreed with the expected hash at a checkpoint.</summary>
    public readonly struct DesyncEvent : IEquatable<DesyncEvent>
    {
        /// <summary>Creates an event.</summary>
        public DesyncEvent(int turn, byte playerSlot, ulong reportedHash, ulong expectedHash, bool hasExpectedHash)
        {
            Turn = turn;
            PlayerSlot = playerSlot;
            ReportedHash = reportedHash;
            ExpectedHash = expectedHash;
            HasExpectedHash = hasExpectedHash;
        }

        /// <summary>Checkpoint turn.</summary>
        public int Turn { get; }

        /// <summary>Client slot.</summary>
        public byte PlayerSlot { get; }

        /// <summary>Hash the client reported.</summary>
        public ulong ReportedHash { get; }

        /// <summary>Validator or majority hash (0 when <see cref="HasExpectedHash"/> is false).</summary>
        public ulong ExpectedHash { get; }

        /// <summary>False when majority mode found no strict majority; every reporting client is then flagged.</summary>
        public bool HasExpectedHash { get; }

        /// <summary>Equality.</summary>
        public static bool operator ==(DesyncEvent left, DesyncEvent right) => left.Equals(right);

        /// <summary>Inequality.</summary>
        public static bool operator !=(DesyncEvent left, DesyncEvent right) => !left.Equals(right);

        /// <inheritdoc />
        public bool Equals(DesyncEvent other) =>
            Turn == other.Turn && PlayerSlot == other.PlayerSlot && ReportedHash == other.ReportedHash &&
            ExpectedHash == other.ExpectedHash && HasExpectedHash == other.HasExpectedHash;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is DesyncEvent other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((Turn * 31) ^ PlayerSlot ^ (int)ReportedHash ^ (int)(ExpectedHash >> 7));
    }
}
