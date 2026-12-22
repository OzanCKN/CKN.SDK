using System;
using CKN.Sdk.Primitives;
using CKN.Sdk.Primitives.Binary;

namespace CKN.Sdk.Game.Replay
{
    /// <summary>How the match ended: game-defined end reason, number of turns played and game-defined result data.</summary>
    public sealed class ReplayFooter
    {
        private readonly byte[] _result;

        /// <summary>Creates a footer.</summary>
        /// <param name="turnCount">Number of turn bundles in the replay.</param>
        /// <param name="endReason">Game-defined end reason (victory, surrender, disconnect …).</param>
        /// <param name="result">Game-defined result data (winners, scores).</param>
        public ReplayFooter(int turnCount, byte endReason, ReadOnlySpan<byte> result)
        {
            TurnCount = Guard.NotNegative(turnCount, nameof(turnCount));
            EndReason = endReason;
            _result = result.ToArray();
        }

        /// <summary>Number of turn bundles.</summary>
        public int TurnCount { get; }

        /// <summary>Game-defined end reason.</summary>
        public byte EndReason { get; }

        /// <summary>Game-defined result data.</summary>
        public ReadOnlySpan<byte> Result => _result;

        internal void WritePayload(ByteBufferWriter writer)
        {
            writer.WriteVarUInt64((ulong)TurnCount);
            writer.WriteByte(EndReason);
            writer.WriteLengthPrefixedBytes(_result);
        }

        internal static ReplayError TryRead(ReadOnlySpan<byte> payload, ReplayLimits limits, out ReplayFooter? footer)
        {
            footer = null;
            var reader = new SpanReader(payload);
            if (!reader.TryReadVarUInt64(out ulong turnCount) || turnCount > int.MaxValue)
            {
                return ReplayError.Malformed;
            }

            if (!reader.TryReadByte(out byte endReason))
            {
                return ReplayError.Truncated;
            }

            if (!reader.TryReadLengthPrefixedBytes(limits.MaxResultBytes, out ReadOnlySpan<byte> result))
            {
                return ReplayError.Malformed;
            }

            if (!reader.IsAtEnd)
            {
                return ReplayError.TrailingBytes;
            }

            footer = new ReplayFooter((int)turnCount, endReason, result);
            return ReplayError.None;
        }
    }
}
