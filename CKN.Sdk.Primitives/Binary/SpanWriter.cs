using System;
using System.Buffers.Binary;

namespace CKN.Sdk.Primitives.Binary
{
    /// <summary>
    /// Writes little-endian binary data into a caller-provided buffer without allocating.
    /// </summary>
    /// <remarks>
    /// Overflow is sticky instead of throwing: once a write does not fit, <see cref="HasOverflowed"/> becomes
    /// <see langword="true"/> and later writes are ignored. Check it once after writing a whole message; this keeps
    /// encoders short and makes a too-small buffer impossible to miss.
    /// </remarks>
    public ref struct SpanWriter
    {
        private readonly Span<byte> _buffer;
        private int _position;
        private bool _overflowed;

        /// <summary>Creates a writer over <paramref name="buffer"/>.</summary>
        public SpanWriter(Span<byte> buffer)
        {
            _buffer = buffer;
            _position = 0;
            _overflowed = false;
        }

        /// <summary>Number of bytes written.</summary>
        public int Position => _position;

        /// <summary>Bytes still available.</summary>
        public int Remaining => _buffer.Length - _position;

        /// <summary><see langword="true"/> when a write did not fit; the written data is then incomplete.</summary>
        public bool HasOverflowed => _overflowed;

        /// <summary>The bytes written so far.</summary>
        public ReadOnlySpan<byte> Written => _buffer.Slice(0, _position);

        /// <summary>Writes one byte.</summary>
        public void WriteByte(byte value)
        {
            if (Reserve(1, out Span<byte> target))
            {
                target[0] = value;
            }
        }

        /// <summary>Writes a Boolean as one byte (1 or 0).</summary>
        public void WriteBoolean(bool value) => WriteByte(value ? (byte)1 : (byte)0);

        /// <summary>Writes a 16-bit integer.</summary>
        public void WriteInt16(short value)
        {
            if (Reserve(2, out Span<byte> target))
            {
                BinaryPrimitives.WriteInt16LittleEndian(target, value);
            }
        }

        /// <summary>Writes an unsigned 16-bit integer.</summary>
        public void WriteUInt16(ushort value)
        {
            if (Reserve(2, out Span<byte> target))
            {
                BinaryPrimitives.WriteUInt16LittleEndian(target, value);
            }
        }

        /// <summary>Writes a 32-bit integer.</summary>
        public void WriteInt32(int value)
        {
            if (Reserve(4, out Span<byte> target))
            {
                BinaryPrimitives.WriteInt32LittleEndian(target, value);
            }
        }

        /// <summary>Writes an unsigned 32-bit integer.</summary>
        public void WriteUInt32(uint value)
        {
            if (Reserve(4, out Span<byte> target))
            {
                BinaryPrimitives.WriteUInt32LittleEndian(target, value);
            }
        }

        /// <summary>Writes a 64-bit integer.</summary>
        public void WriteInt64(long value)
        {
            if (Reserve(8, out Span<byte> target))
            {
                BinaryPrimitives.WriteInt64LittleEndian(target, value);
            }
        }

        /// <summary>Writes an unsigned 64-bit integer.</summary>
        public void WriteUInt64(ulong value)
        {
            if (Reserve(8, out Span<byte> target))
            {
                BinaryPrimitives.WriteUInt64LittleEndian(target, value);
            }
        }

        /// <summary>Writes an unsigned varint (see <see cref="VarInt"/>).</summary>
        public void WriteVarUInt64(ulong value)
        {
            if (Reserve(VarInt.GetLength(value), out Span<byte> target))
            {
                VarInt.TryWrite(target, value, out _);
            }
        }

        /// <summary>Writes a signed value as a ZigZag varint.</summary>
        public void WriteVarInt64(long value) => WriteVarUInt64(VarInt.ZigZagEncode(value));

        /// <summary>Writes raw bytes.</summary>
        public void WriteBytes(ReadOnlySpan<byte> value)
        {
            if (Reserve(value.Length, out Span<byte> target))
            {
                value.CopyTo(target);
            }
        }

        /// <summary>Writes a varint length prefix followed by the bytes.</summary>
        public void WriteLengthPrefixedBytes(ReadOnlySpan<byte> value)
        {
            WriteVarUInt64((ulong)value.Length);
            WriteBytes(value);
        }

        private bool Reserve(int count, out Span<byte> target)
        {
            if (_overflowed || count > _buffer.Length - _position)
            {
                _overflowed = true;
                target = default;
                return false;
            }

            target = _buffer.Slice(_position, count);
            _position += count;
            return true;
        }
    }
}
