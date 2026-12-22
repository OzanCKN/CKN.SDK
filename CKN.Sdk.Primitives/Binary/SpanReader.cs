using System;
using System.Buffers.Binary;

namespace CKN.Sdk.Primitives.Binary
{
    /// <summary>
    /// Reads little-endian binary data from a buffer with explicit bounds checks. Every read is a <c>Try…</c> method
    /// that returns <see langword="false"/> instead of throwing, which is the right shape for untrusted input such as
    /// network packets, replays and build codes.
    /// </summary>
    /// <remarks>A failed read does not advance the reader.</remarks>
    public ref struct SpanReader
    {
        private readonly ReadOnlySpan<byte> _buffer;
        private int _position;

        /// <summary>Creates a reader over <paramref name="buffer"/>.</summary>
        public SpanReader(ReadOnlySpan<byte> buffer)
        {
            _buffer = buffer;
            _position = 0;
        }

        /// <summary>Number of bytes consumed.</summary>
        public int Position => _position;

        /// <summary>Number of bytes left.</summary>
        public int RemainingCount => _buffer.Length - _position;

        /// <summary>The bytes not read yet.</summary>
        public ReadOnlySpan<byte> Remaining => _buffer.Slice(_position);

        /// <summary><see langword="true"/> when every byte has been read.</summary>
        public bool IsAtEnd => _position == _buffer.Length;

        /// <summary>Reads one byte.</summary>
        public bool TryReadByte(out byte value)
        {
            if (_position < _buffer.Length)
            {
                value = _buffer[_position++];
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>Reads a Boolean; only the bytes 0 and 1 are accepted (canonical form).</summary>
        public bool TryReadBoolean(out bool value)
        {
            if (_position < _buffer.Length && _buffer[_position] <= 1)
            {
                value = _buffer[_position++] == 1;
                return true;
            }

            value = false;
            return false;
        }

        /// <summary>Reads a 16-bit integer.</summary>
        public bool TryReadInt16(out short value)
        {
            if (TryTake(2, out ReadOnlySpan<byte> bytes))
            {
                value = BinaryPrimitives.ReadInt16LittleEndian(bytes);
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>Reads an unsigned 16-bit integer.</summary>
        public bool TryReadUInt16(out ushort value)
        {
            if (TryTake(2, out ReadOnlySpan<byte> bytes))
            {
                value = BinaryPrimitives.ReadUInt16LittleEndian(bytes);
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>Reads a 32-bit integer.</summary>
        public bool TryReadInt32(out int value)
        {
            if (TryTake(4, out ReadOnlySpan<byte> bytes))
            {
                value = BinaryPrimitives.ReadInt32LittleEndian(bytes);
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>Reads an unsigned 32-bit integer.</summary>
        public bool TryReadUInt32(out uint value)
        {
            if (TryTake(4, out ReadOnlySpan<byte> bytes))
            {
                value = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>Reads a 64-bit integer.</summary>
        public bool TryReadInt64(out long value)
        {
            if (TryTake(8, out ReadOnlySpan<byte> bytes))
            {
                value = BinaryPrimitives.ReadInt64LittleEndian(bytes);
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>Reads an unsigned 64-bit integer.</summary>
        public bool TryReadUInt64(out ulong value)
        {
            if (TryTake(8, out ReadOnlySpan<byte> bytes))
            {
                value = BinaryPrimitives.ReadUInt64LittleEndian(bytes);
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>Reads a canonical unsigned varint.</summary>
        public bool TryReadVarUInt64(out ulong value)
        {
            if (VarInt.TryRead(_buffer.Slice(_position), out value, out int length))
            {
                _position += length;
                return true;
            }

            return false;
        }

        /// <summary>Reads a canonical unsigned varint that must not exceed <paramref name="maxValue"/>.</summary>
        public bool TryReadVarUInt32(uint maxValue, out uint value)
        {
            if (VarInt.TryRead(_buffer.Slice(_position), out ulong wide, out int length) && wide <= maxValue)
            {
                _position += length;
                value = (uint)wide;
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>Reads a ZigZag varint.</summary>
        public bool TryReadVarInt64(out long value)
        {
            if (TryReadVarUInt64(out ulong raw))
            {
                value = VarInt.ZigZagDecode(raw);
                return true;
            }

            value = 0;
            return false;
        }

        /// <summary>Reads exactly <paramref name="count"/> bytes.</summary>
        public bool TryReadBytes(int count, out ReadOnlySpan<byte> value)
        {
            if (count >= 0 && TryTake(count, out value))
            {
                return true;
            }

            value = default;
            return false;
        }

        /// <summary>Reads a varint length prefix (at most <paramref name="maxLength"/>) and that many bytes.</summary>
        public bool TryReadLengthPrefixedBytes(int maxLength, out ReadOnlySpan<byte> value)
        {
            int start = _position;
            if (maxLength >= 0 &&
                TryReadVarUInt32((uint)maxLength, out uint length) &&
                TryTake((int)length, out value))
            {
                return true;
            }

            _position = start;
            value = default;
            return false;
        }

        private bool TryTake(int count, out ReadOnlySpan<byte> bytes)
        {
            if (count <= _buffer.Length - _position)
            {
                bytes = _buffer.Slice(_position, count);
                _position += count;
                return true;
            }

            bytes = default;
            return false;
        }
    }
}
