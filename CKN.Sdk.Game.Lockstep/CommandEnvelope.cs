using System;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// One player command as it travels through the relay: who sent it, its per-player sequence number, the turn it
    /// executes on, a game-defined type and an opaque payload. The game decodes the payload; this layer only enforces
    /// limits and order.
    /// </summary>
    public readonly struct CommandEnvelope : IEquatable<CommandEnvelope>
    {
        /// <summary>Creates an envelope.</summary>
        public CommandEnvelope(byte playerSlot, uint sequence, int targetTurn, ushort commandType, ReadOnlyMemory<byte> payload)
        {
            PlayerSlot = playerSlot;
            Sequence = sequence;
            TargetTurn = targetTurn;
            CommandType = commandType;
            Payload = payload;
        }

        /// <summary>Sender's player slot.</summary>
        public byte PlayerSlot { get; }

        /// <summary>Per-player sequence number; strictly increasing over the whole match (anti-replay).</summary>
        public uint Sequence { get; }

        /// <summary>Turn on which the command executes.</summary>
        public int TargetTurn { get; }

        /// <summary>Game-defined command type.</summary>
        public ushort CommandType { get; }

        /// <summary>Game-defined payload.</summary>
        public ReadOnlyMemory<byte> Payload { get; }

        /// <summary>Equality (payload compared by content).</summary>
        public static bool operator ==(CommandEnvelope left, CommandEnvelope right) => left.Equals(right);

        /// <summary>Inequality.</summary>
        public static bool operator !=(CommandEnvelope left, CommandEnvelope right) => !left.Equals(right);

        /// <summary>Canonical order inside a bundle: by player slot, then sequence. Total because (slot, sequence) is unique.</summary>
        public static int CompareCanonical(CommandEnvelope left, CommandEnvelope right)
        {
            if (left.PlayerSlot != right.PlayerSlot)
            {
                return left.PlayerSlot < right.PlayerSlot ? -1 : 1;
            }

            return left.Sequence == right.Sequence ? 0 : (left.Sequence < right.Sequence ? -1 : 1);
        }

        /// <inheritdoc />
        public bool Equals(CommandEnvelope other) =>
            PlayerSlot == other.PlayerSlot &&
            Sequence == other.Sequence &&
            TargetTurn == other.TargetTurn &&
            CommandType == other.CommandType &&
            Payload.Span.SequenceEqual(other.Payload.Span);

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is CommandEnvelope other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((int)((PlayerSlot * 16777619u) ^ Sequence ^ ((uint)TargetTurn << 7) ^ CommandType));
    }
}
