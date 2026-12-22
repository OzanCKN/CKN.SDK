using System;
using System.Buffers;
using CKN.Sdk.Primitives;
using CKN.Sdk.Primitives.Binary;

namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// Canonical binary encoding of command batches (client → relay) and turn bundles (relay → clients, validator, replay).
    /// Every message has exactly one valid encoding: variable-length integers must be minimal, fields must be in range,
    /// commands must be ordered and nothing may follow the last field. Decoding the encoding of a value and encoding it
    /// again therefore yields identical bytes, which is what makes the bundle stream hashable and replayable.
    /// </summary>
    /// <remarks>
    /// <para>Batch, format version 1 (the player slot is not on the wire; the relay takes it from the connection):</para>
    /// <code>
    /// u8 version | varuint targetTurn | varuint count | count × ( varuint sequence | u16 commandType | varuint length | payload )
    /// </code>
    /// <para>Bundle, format version 1:</para>
    /// <code>
    /// u8 version | varuint turn | u8 inputDelay | varuint count | count × ( u8 slot | varuint sequence | u16 commandType | varuint length | payload )
    /// </code>
    /// <para>All fixed-width integers are little-endian; varuint is unsigned LEB128.</para>
    /// </remarks>
    public static class LockstepCodec
    {
        /// <summary>Current batch wire format version.</summary>
        public const byte BatchFormatVersion = 1;

        /// <summary>Current bundle wire format version.</summary>
        public const byte BundleFormatVersion = 1;

        /// <summary>Upper bound of a bundle header (version, turn, input delay, count) in bytes.</summary>
        internal const int MaxBundleHeaderLength = 1 + VarInt.MaxLength32 + 1 + VarInt.MaxLength32;

        /// <summary>Encoded length of a batch in bytes.</summary>
        public static int GetEncodedLength(CommandBatch batch)
        {
            Guard.NotNull(batch, nameof(batch));
            int length = 1 + VarInt.GetLength((ulong)batch.TargetTurn) + VarInt.GetLength((ulong)batch.Count);
            ReadOnlySpan<CommandEnvelope> commands = batch.AsSpan();
            for (int i = 0; i < commands.Length; i++)
            {
                length += GetBatchCommandLength(commands[i]);
            }

            return length;
        }

        /// <summary>Encoded length of a bundle in bytes.</summary>
        public static int GetEncodedLength(TurnBundle bundle)
        {
            Guard.NotNull(bundle, nameof(bundle));
            int length = 1 + VarInt.GetLength((ulong)bundle.Turn) + 1 + VarInt.GetLength((ulong)bundle.Count);
            ReadOnlySpan<CommandEnvelope> commands = bundle.AsSpan();
            for (int i = 0; i < commands.Length; i++)
            {
                length += GetBundleCommandLength(commands[i]);
            }

            return length;
        }

        /// <summary>
        /// Checks a batch against <paramref name="limits"/> before sending, so an honest client never produces a batch the
        /// relay rejects.
        /// </summary>
        public static LockstepError Validate(CommandBatch batch, LockstepLimits limits)
        {
            Guard.NotNull(batch, nameof(batch));
            Guard.NotNull(limits, nameof(limits));
            if (batch.Count > limits.MaxCommandsPerPlayerPerTurn)
            {
                return LockstepError.TooManyCommands;
            }

            ReadOnlySpan<CommandEnvelope> commands = batch.AsSpan();
            for (int i = 0; i < commands.Length; i++)
            {
                if (commands[i].Payload.Length > limits.MaxPayloadBytes)
                {
                    return LockstepError.PayloadTooLarge;
                }
            }

            return GetEncodedLength(batch) > limits.MaxBatchBytes ? LockstepError.TooLarge : LockstepError.None;
        }

        /// <summary>Encodes a batch into <paramref name="writer"/>.</summary>
        public static void Encode(CommandBatch batch, IBufferWriter<byte> writer)
        {
            Guard.NotNull(writer, nameof(writer));
            int length = GetEncodedLength(batch);
            Span<byte> destination = writer.GetSpan(length).Slice(0, length);
            var span = new SpanWriter(destination);
            span.WriteByte(BatchFormatVersion);
            span.WriteVarUInt64((ulong)batch.TargetTurn);
            span.WriteVarUInt64((ulong)batch.Count);
            ReadOnlySpan<CommandEnvelope> commands = batch.AsSpan();
            for (int i = 0; i < commands.Length; i++)
            {
                span.WriteVarUInt64(commands[i].Sequence);
                span.WriteUInt16(commands[i].CommandType);
                span.WriteLengthPrefixedBytes(commands[i].Payload.Span);
            }

            writer.Advance(length);
        }

        /// <summary>Encodes a bundle into <paramref name="writer"/>.</summary>
        public static void Encode(TurnBundle bundle, IBufferWriter<byte> writer)
        {
            Guard.NotNull(writer, nameof(writer));
            int length = GetEncodedLength(bundle);
            Span<byte> destination = writer.GetSpan(length).Slice(0, length);
            var span = new SpanWriter(destination);
            span.WriteByte(BundleFormatVersion);
            span.WriteVarUInt64((ulong)bundle.Turn);
            span.WriteByte((byte)bundle.InputDelay);
            span.WriteVarUInt64((ulong)bundle.Count);
            ReadOnlySpan<CommandEnvelope> commands = bundle.AsSpan();
            for (int i = 0; i < commands.Length; i++)
            {
                span.WriteByte(commands[i].PlayerSlot);
                span.WriteVarUInt64(commands[i].Sequence);
                span.WriteUInt16(commands[i].CommandType);
                span.WriteLengthPrefixedBytes(commands[i].Payload.Span);
            }

            writer.Advance(length);
        }

        /// <summary>Encodes a batch into a new array.</summary>
        public static byte[] Encode(CommandBatch batch)
        {
            var writer = new ByteBufferWriter(GetEncodedLength(batch));
            Encode(batch, writer);
            return writer.ToArray();
        }

        /// <summary>Encodes a bundle into a new array.</summary>
        public static byte[] Encode(TurnBundle bundle)
        {
            var writer = new ByteBufferWriter(GetEncodedLength(bundle));
            Encode(bundle, writer);
            return writer.ToArray();
        }

        /// <summary>
        /// Decodes and validates a batch. Payloads point into one private copy of <paramref name="data"/>, so the caller may
        /// reuse its receive buffer immediately.
        /// </summary>
        /// <param name="playerSlot">Slot of the authenticated connection the bytes arrived on.</param>
        /// <param name="data">Received bytes.</param>
        /// <param name="limits">Limits to enforce.</param>
        /// <param name="batch">The batch when the result is <see cref="LockstepError.None"/>.</param>
        public static LockstepError TryDecode(byte playerSlot, ReadOnlySpan<byte> data, LockstepLimits limits, out CommandBatch? batch)
        {
            Guard.NotNull(limits, nameof(limits));
            batch = null;
            if (data.Length > limits.MaxBatchBytes)
            {
                return LockstepError.TooLarge;
            }

            if (playerSlot >= limits.MaxPlayers)
            {
                return LockstepError.InvalidSlot;
            }

            byte[] owned = data.ToArray();
            var reader = new SpanReader(owned);
            if (!reader.TryReadByte(out byte version))
            {
                return LockstepError.Truncated;
            }

            if (version != BatchFormatVersion)
            {
                return LockstepError.UnsupportedVersion;
            }

            LockstepError error = ReadTurn(ref reader, out int targetTurn);
            if (error != LockstepError.None)
            {
                return error;
            }

            error = ReadCount(ref reader, limits.MaxCommandsPerPlayerPerTurn, out int count);
            if (error != LockstepError.None)
            {
                return error;
            }

            var commands = count == 0 ? Array.Empty<CommandEnvelope>() : new CommandEnvelope[count];
            ulong previousSequence = 0;
            for (int i = 0; i < count; i++)
            {
                error = ReadCommandBody(ref reader, owned, limits, out uint sequence, out ushort commandType, out ReadOnlyMemory<byte> payload);
                if (error != LockstepError.None)
                {
                    return error;
                }

                if (i > 0 && sequence <= previousSequence)
                {
                    return LockstepError.SequenceNotIncreasing;
                }

                previousSequence = sequence;
                commands[i] = new CommandEnvelope(playerSlot, sequence, targetTurn, commandType, payload);
            }

            if (!reader.IsAtEnd)
            {
                return LockstepError.TrailingBytes;
            }

            batch = CommandBatch.FromValidated(playerSlot, targetTurn, commands);
            return LockstepError.None;
        }

        /// <summary>
        /// Decodes and validates a bundle (from the relay or from a replay file). Payloads point into one private copy of
        /// <paramref name="data"/>.
        /// </summary>
        public static LockstepError TryDecode(ReadOnlySpan<byte> data, LockstepLimits limits, out TurnBundle? bundle)
        {
            Guard.NotNull(limits, nameof(limits));
            bundle = null;
            if (data.Length > limits.MaxBundleBytes)
            {
                return LockstepError.TooLarge;
            }

            byte[] owned = data.ToArray();
            var reader = new SpanReader(owned);
            if (!reader.TryReadByte(out byte version))
            {
                return LockstepError.Truncated;
            }

            if (version != BundleFormatVersion)
            {
                return LockstepError.UnsupportedVersion;
            }

            LockstepError error = ReadTurn(ref reader, out int turn);
            if (error != LockstepError.None)
            {
                return error;
            }

            if (!reader.TryReadByte(out byte inputDelay))
            {
                return LockstepError.Truncated;
            }

            if (inputDelay == 0 || inputDelay > limits.MaxTurnWindow)
            {
                return LockstepError.InvalidInputDelay;
            }

            error = ReadCount(ref reader, limits.MaxPlayers * limits.MaxCommandsPerPlayerPerTurn, out int count);
            if (error != LockstepError.None)
            {
                return error;
            }

            var commands = count == 0 ? Array.Empty<CommandEnvelope>() : new CommandEnvelope[count];
            int runSlot = -1;
            int runLength = 0;
            uint previousSequence = 0;
            for (int i = 0; i < count; i++)
            {
                if (!reader.TryReadByte(out byte slot))
                {
                    return LockstepError.Truncated;
                }

                if (slot >= limits.MaxPlayers)
                {
                    return LockstepError.InvalidSlot;
                }

                error = ReadCommandBody(ref reader, owned, limits, out uint sequence, out ushort commandType, out ReadOnlyMemory<byte> payload);
                if (error != LockstepError.None)
                {
                    return error;
                }

                if (slot == runSlot)
                {
                    if (sequence <= previousSequence)
                    {
                        return LockstepError.NotCanonicalOrder;
                    }

                    if (++runLength > limits.MaxCommandsPerPlayerPerTurn)
                    {
                        return LockstepError.TooManyCommands;
                    }
                }
                else
                {
                    if (slot < runSlot)
                    {
                        return LockstepError.NotCanonicalOrder;
                    }

                    runSlot = slot;
                    runLength = 1;
                }

                previousSequence = sequence;
                commands[i] = new CommandEnvelope(slot, sequence, turn, commandType, payload);
            }

            if (!reader.IsAtEnd)
            {
                return LockstepError.TrailingBytes;
            }

            bundle = TurnBundle.FromValidated(turn, inputDelay, commands);
            return LockstepError.None;
        }

        /// <summary>Bytes one command occupies inside a batch.</summary>
        internal static int GetBatchCommandLength(CommandEnvelope command) =>
            VarInt.GetLength(command.Sequence) + 2 + VarInt.GetLength((ulong)command.Payload.Length) + command.Payload.Length;

        /// <summary>Bytes one command occupies inside a bundle (batch form plus the slot byte).</summary>
        internal static int GetBundleCommandLength(CommandEnvelope command) => 1 + GetBatchCommandLength(command);

        private static LockstepError ReadTurn(ref SpanReader reader, out int turn)
        {
            turn = 0;
            if (reader.IsAtEnd)
            {
                return LockstepError.Truncated;
            }

            if (!reader.TryReadVarUInt64(out ulong raw))
            {
                return reader.IsAtEnd ? LockstepError.Truncated : LockstepError.Malformed;
            }

            if (raw > int.MaxValue)
            {
                return LockstepError.InvalidTurn;
            }

            turn = (int)raw;
            return LockstepError.None;
        }

        private static LockstepError ReadCount(ref SpanReader reader, int max, out int count)
        {
            count = 0;
            if (reader.IsAtEnd)
            {
                return LockstepError.Truncated;
            }

            if (!reader.TryReadVarUInt64(out ulong raw))
            {
                return reader.IsAtEnd ? LockstepError.Truncated : LockstepError.Malformed;
            }

            if (raw > (ulong)max)
            {
                return LockstepError.TooManyCommands;
            }

            // Every command needs at least 4 bytes (sequence, type, length); reject impossible counts before allocating.
            if (raw * 4 > (ulong)reader.RemainingCount)
            {
                return LockstepError.Truncated;
            }

            count = (int)raw;
            return LockstepError.None;
        }

        private static LockstepError ReadCommandBody(
            ref SpanReader reader,
            byte[] owned,
            LockstepLimits limits,
            out uint sequence,
            out ushort commandType,
            out ReadOnlyMemory<byte> payload)
        {
            sequence = 0;
            commandType = 0;
            payload = default;
            if (reader.IsAtEnd)
            {
                return LockstepError.Truncated;
            }

            if (!reader.TryReadVarUInt64(out ulong rawSequence))
            {
                return reader.IsAtEnd ? LockstepError.Truncated : LockstepError.Malformed;
            }

            if (rawSequence > uint.MaxValue)
            {
                return LockstepError.Malformed;
            }

            if (!reader.TryReadUInt16(out commandType))
            {
                return LockstepError.Truncated;
            }

            if (reader.IsAtEnd)
            {
                return LockstepError.Truncated;
            }

            if (!reader.TryReadVarUInt64(out ulong length))
            {
                return reader.IsAtEnd ? LockstepError.Truncated : LockstepError.Malformed;
            }

            if (length > (ulong)limits.MaxPayloadBytes)
            {
                return LockstepError.PayloadTooLarge;
            }

            int offset = reader.Position;
            if (!reader.TryReadBytes((int)length, out _))
            {
                return LockstepError.Truncated;
            }

            sequence = (uint)rawSequence;
            payload = new ReadOnlyMemory<byte>(owned, offset, (int)length);
            return LockstepError.None;
        }
    }
}
