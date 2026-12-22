using System;
using System.Buffers;
using System.Buffers.Binary;

namespace CKN.Sdk.Primitives.Binary
{
    /// <summary>
    /// A growable byte buffer with little-endian write helpers; also an <see cref="IBufferWriter{T}"/> for APIs that
    /// write into one. netstandard2.1 has no <c>ArrayBufferWriter&lt;T&gt;</c>, so this fills that gap.
    /// </summary>
    /// <remarks>Reuse one instance with <see cref="Clear"/> to avoid allocations in hot paths.</remarks>
    public sealed class ByteBufferWriter : IBufferWriter<byte>
    {
        private const int DefaultCapacity = 256;
        private const int MaximumCapacity = 0x7FFFFFC7; // largest byte array length on .NET

        private byte[] _buffer;
        private int _count;

        /// <summary>Creates a writer.</summary>
        /// <param name="initialCapacity">Initial capacity in bytes.</param>
        public ByteBufferWriter(int initialCapacity = DefaultCapacity)
        {
            Guard.NotNegative(initialCapacity, nameof(initialCapacity));
            _buffer = initialCapacity == 0 ? Array.Empty<byte>() : new byte[initialCapacity];
        }

        /// <summary>Number of bytes written.</summary>
        public int WrittenCount => _count;

        /// <summary>The bytes written so far.</summary>
        public ReadOnlySpan<byte> WrittenSpan => _buffer.AsSpan(0, _count);

        /// <summary>The bytes written so far.</summary>
        public ReadOnlyMemory<byte> WrittenMemory => _buffer.AsMemory(0, _count);

        /// <summary>Forgets the written bytes and keeps the capacity.</summary>
        public void Clear() => _count = 0;

        /// <summary>Copies the written bytes into a new array.</summary>
        public byte[] ToArray() => WrittenSpan.ToArray();

        /// <inheritdoc />
        public void Advance(int count)
        {
            if (count < 0 || count > _buffer.Length - _count)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            _count += count;
        }

        /// <inheritdoc />
        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return _buffer.AsMemory(_count);
        }

        /// <inheritdoc />
        public Span<byte> GetSpan(int sizeHint = 0)
        {
            EnsureCapacity(sizeHint);
            return _buffer.AsSpan(_count);
        }

        /// <summary>Writes one byte.</summary>
        public void WriteByte(byte value)
        {
            EnsureCapacity(1);
            _buffer[_count++] = value;
        }

        /// <summary>Writes a Boolean as one byte (1 or 0).</summary>
        public void WriteBoolean(bool value) => WriteByte(value ? (byte)1 : (byte)0);

        /// <summary>Writes a 16-bit integer.</summary>
        public void WriteInt16(short value)
        {
            BinaryPrimitives.WriteInt16LittleEndian(GetSpan(2), value);
            _count += 2;
        }

        /// <summary>Writes an unsigned 16-bit integer.</summary>
        public void WriteUInt16(ushort value)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(GetSpan(2), value);
            _count += 2;
        }

        /// <summary>Writes a 32-bit integer.</summary>
        public void WriteInt32(int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(GetSpan(4), value);
            _count += 4;
        }

        /// <summary>Writes an unsigned 32-bit integer.</summary>
        public void WriteUInt32(uint value)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(GetSpan(4), value);
            _count += 4;
        }

        /// <summary>Writes a 64-bit integer.</summary>
        public void WriteInt64(long value)
        {
            BinaryPrimitives.WriteInt64LittleEndian(GetSpan(8), value);
            _count += 8;
        }

        /// <summary>Writes an unsigned 64-bit integer.</summary>
        public void WriteUInt64(ulong value)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(GetSpan(8), value);
            _count += 8;
        }

        /// <summary>Writes an unsigned varint (see <see cref="VarInt"/>).</summary>
        public void WriteVarUInt64(ulong value)
        {
            VarInt.TryWrite(GetSpan(VarInt.MaxLength64), value, out int written);
            _count += written;
        }

        /// <summary>Writes a signed value as a ZigZag varint.</summary>
        public void WriteVarInt64(long value) => WriteVarUInt64(VarInt.ZigZagEncode(value));

        /// <summary>Writes raw bytes.</summary>
        public void WriteBytes(ReadOnlySpan<byte> value)
        {
            value.CopyTo(GetSpan(value.Length));
            _count += value.Length;
        }

        /// <summary>Writes a varint length prefix followed by the bytes.</summary>
        public void WriteLengthPrefixedBytes(ReadOnlySpan<byte> value)
        {
            WriteVarUInt64((ulong)value.Length);
            WriteBytes(value);
        }

        private void EnsureCapacity(int sizeHint)
        {
            if (sizeHint < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sizeHint));
            }

            if (sizeHint == 0)
            {
                sizeHint = 1;
            }

            if (sizeHint <= _buffer.Length - _count)
            {
                return;
            }

            long required = (long)_count + sizeHint;
            if (required > MaximumCapacity)
            {
                throw new InvalidOperationException("The buffer cannot grow beyond the maximum array length.");
            }

            long doubled = (long)_buffer.Length * 2;
            long newCapacity = doubled > required ? doubled : required;
            if (newCapacity < DefaultCapacity)
            {
                newCapacity = DefaultCapacity;
            }

            if (newCapacity > MaximumCapacity)
            {
                newCapacity = MaximumCapacity;
            }

            Array.Resize(ref _buffer, (int)newCapacity);
        }
    }
}
