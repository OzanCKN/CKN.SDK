using System;
using System.Buffers.Binary;

namespace CKN.Sdk.Primitives.Hashing
{
    /// <summary>
    /// xxHash64 (XXH64), a fast 64-bit non-cryptographic hash, implemented from the public specification so the result
    /// is identical on .NET, Unity Mono and IL2CPP. Use the static <see cref="Hash(ReadOnlySpan{byte}, ulong)"/> for one
    /// buffer, or an instance to hash data that arrives in pieces (for example a simulation state hash).
    /// </summary>
    /// <remarks>
    /// Typed appends (<see cref="AppendInt32(int)"/> and friends) write little-endian bytes, so the digest does not
    /// depend on the platform's endianness (DET-10, DET-11). Not a cryptographic hash.
    /// </remarks>
    public sealed class XxHash64
    {
        private const ulong Prime1 = 0x9E3779B185EBCA87ul;
        private const ulong Prime2 = 0xC2B2AE3D27D4EB4Ful;
        private const ulong Prime3 = 0x165667B19E3779F9ul;
        private const ulong Prime4 = 0x85EBCA77C2B2AE63ul;
        private const ulong Prime5 = 0x27D4EB2F165667C5ul;
        private const int StripeSize = 32;

        private readonly byte[] _buffer = new byte[StripeSize];
        private ulong _seed;
        private ulong _v1;
        private ulong _v2;
        private ulong _v3;
        private ulong _v4;
        private ulong _totalLength;
        private int _bufferedCount;

        /// <summary>Creates a streaming hasher.</summary>
        /// <param name="seed">Seed; 0 gives the standard XXH64 values.</param>
        public XxHash64(ulong seed = 0)
        {
            Reset(seed);
        }

        /// <summary>Total number of bytes appended since the last reset.</summary>
        public ulong Length => _totalLength;

        /// <summary>Computes XXH64 of <paramref name="data"/> in one call.</summary>
        /// <param name="data">Bytes to hash.</param>
        /// <param name="seed">Seed; 0 gives the standard XXH64 values.</param>
        public static ulong Hash(ReadOnlySpan<byte> data, ulong seed = 0)
        {
            int length = data.Length;
            int offset = 0;
            ulong hash;

            if (length >= StripeSize)
            {
                ulong v1 = unchecked(seed + Prime1 + Prime2);
                ulong v2 = unchecked(seed + Prime2);
                ulong v3 = seed;
                ulong v4 = unchecked(seed - Prime1);
                int limit = length - StripeSize;
                do
                {
                    v1 = Round(v1, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset)));
                    v2 = Round(v2, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset + 8)));
                    v3 = Round(v3, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset + 16)));
                    v4 = Round(v4, BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset + 24)));
                    offset += StripeSize;
                }
                while (offset <= limit);

                hash = MergeAccumulators(v1, v2, v3, v4);
            }
            else
            {
                hash = unchecked(seed + Prime5);
            }

            hash = unchecked(hash + (ulong)length);
            return Finish(hash, data.Slice(offset));
        }

        /// <summary>Starts a new hash with the given seed.</summary>
        public void Reset(ulong seed = 0)
        {
            _seed = seed;
            _v1 = unchecked(seed + Prime1 + Prime2);
            _v2 = unchecked(seed + Prime2);
            _v3 = seed;
            _v4 = unchecked(seed - Prime1);
            _totalLength = 0;
            _bufferedCount = 0;
        }

        /// <summary>Appends bytes.</summary>
        public void Append(ReadOnlySpan<byte> data)
        {
            _totalLength = unchecked(_totalLength + (ulong)data.Length);

            if (_bufferedCount > 0)
            {
                int take = StripeSize - _bufferedCount;
                if (data.Length < take)
                {
                    data.CopyTo(_buffer.AsSpan(_bufferedCount));
                    _bufferedCount += data.Length;
                    return;
                }

                data.Slice(0, take).CopyTo(_buffer.AsSpan(_bufferedCount));
                ConsumeStripe(_buffer);
                data = data.Slice(take);
                _bufferedCount = 0;
            }

            while (data.Length >= StripeSize)
            {
                ConsumeStripe(data);
                data = data.Slice(StripeSize);
            }

            if (data.Length > 0)
            {
                data.CopyTo(_buffer);
                _bufferedCount = data.Length;
            }
        }

        /// <summary>Appends one byte.</summary>
        public void AppendByte(byte value)
        {
            _totalLength++;
            _buffer[_bufferedCount++] = value;
            if (_bufferedCount == StripeSize)
            {
                ConsumeStripe(_buffer);
                _bufferedCount = 0;
            }
        }

        /// <summary>Appends a Boolean as one byte (1 or 0).</summary>
        public void AppendBoolean(bool value) => AppendByte(value ? (byte)1 : (byte)0);

        /// <summary>Appends a 32-bit integer (little-endian).</summary>
        public void AppendInt32(int value) => AppendUInt32(unchecked((uint)value));

        /// <summary>Appends an unsigned 32-bit integer (little-endian).</summary>
        public void AppendUInt32(uint value)
        {
            if (_bufferedCount <= StripeSize - 4)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(_buffer.AsSpan(_bufferedCount), value);
                _bufferedCount += 4;
                _totalLength += 4;
                if (_bufferedCount == StripeSize)
                {
                    ConsumeStripe(_buffer);
                    _bufferedCount = 0;
                }

                return;
            }

            // The value straddles a stripe boundary: add it byte by byte (little-endian).
            for (int shift = 0; shift < 32; shift += 8)
            {
                AppendByte(unchecked((byte)(value >> shift)));
            }
        }

        /// <summary>Appends a 64-bit integer (little-endian).</summary>
        public void AppendInt64(long value) => AppendUInt64(unchecked((ulong)value));

        /// <summary>Appends an unsigned 64-bit integer (little-endian).</summary>
        public void AppendUInt64(ulong value)
        {
            if (_bufferedCount <= StripeSize - 8)
            {
                BinaryPrimitives.WriteUInt64LittleEndian(_buffer.AsSpan(_bufferedCount), value);
                _bufferedCount += 8;
                _totalLength += 8;
                if (_bufferedCount == StripeSize)
                {
                    ConsumeStripe(_buffer);
                    _bufferedCount = 0;
                }

                return;
            }

            // The value straddles a stripe boundary: add it byte by byte (little-endian).
            for (int shift = 0; shift < 64; shift += 8)
            {
                AppendByte(unchecked((byte)(value >> shift)));
            }
        }

        /// <summary>Returns the hash of everything appended so far. The hasher can keep accepting data afterwards.</summary>
        public ulong GetCurrentHash()
        {
            ulong hash = _totalLength >= StripeSize
                ? MergeAccumulators(_v1, _v2, _v3, _v4)
                : unchecked(_seed + Prime5);

            hash = unchecked(hash + _totalLength);
            return Finish(hash, _buffer.AsSpan(0, _bufferedCount));
        }

        private static ulong RotateLeft(ulong value, int count) => (value << count) | (value >> (64 - count));

        private static ulong Round(ulong accumulator, ulong input)
        {
            unchecked
            {
                accumulator += input * Prime2;
                accumulator = RotateLeft(accumulator, 31);
                return accumulator * Prime1;
            }
        }

        private static ulong MergeRound(ulong hash, ulong value)
        {
            unchecked
            {
                hash ^= Round(0, value);
                return (hash * Prime1) + Prime4;
            }
        }

        private static ulong MergeAccumulators(ulong v1, ulong v2, ulong v3, ulong v4)
        {
            unchecked
            {
                ulong hash = RotateLeft(v1, 1) + RotateLeft(v2, 7) + RotateLeft(v3, 12) + RotateLeft(v4, 18);
                hash = MergeRound(hash, v1);
                hash = MergeRound(hash, v2);
                hash = MergeRound(hash, v3);
                return MergeRound(hash, v4);
            }
        }

        private static ulong Finish(ulong hash, ReadOnlySpan<byte> remaining)
        {
            unchecked
            {
                int offset = 0;
                while (remaining.Length - offset >= 8)
                {
                    hash ^= Round(0, BinaryPrimitives.ReadUInt64LittleEndian(remaining.Slice(offset)));
                    hash = (RotateLeft(hash, 27) * Prime1) + Prime4;
                    offset += 8;
                }

                if (remaining.Length - offset >= 4)
                {
                    hash ^= BinaryPrimitives.ReadUInt32LittleEndian(remaining.Slice(offset)) * Prime1;
                    hash = (RotateLeft(hash, 23) * Prime2) + Prime3;
                    offset += 4;
                }

                while (offset < remaining.Length)
                {
                    hash ^= remaining[offset] * Prime5;
                    hash = RotateLeft(hash, 11) * Prime1;
                    offset++;
                }

                hash ^= hash >> 33;
                hash *= Prime2;
                hash ^= hash >> 29;
                hash *= Prime3;
                hash ^= hash >> 32;
                return hash;
            }
        }

        private void ConsumeStripe(ReadOnlySpan<byte> stripe)
        {
            _v1 = Round(_v1, BinaryPrimitives.ReadUInt64LittleEndian(stripe));
            _v2 = Round(_v2, BinaryPrimitives.ReadUInt64LittleEndian(stripe.Slice(8)));
            _v3 = Round(_v3, BinaryPrimitives.ReadUInt64LittleEndian(stripe.Slice(16)));
            _v4 = Round(_v4, BinaryPrimitives.ReadUInt64LittleEndian(stripe.Slice(24)));
        }
    }
}
