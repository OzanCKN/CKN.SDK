using System;

namespace CKN.Sdk.Primitives.Binary
{
    /// <summary>
    /// Unsigned LEB128 variable-length integers ("varints") with ZigZag mapping for signed values. Small numbers take
    /// one byte, which keeps command packets and replays compact.
    /// </summary>
    /// <remarks>
    /// Readers are strict: they reject truncated input, values that overflow the target type and <b>non-minimal</b>
    /// encodings (for example <c>0x80 0x00</c> for zero). Accepting only the canonical form means every value has
    /// exactly one byte representation, so hashes and signatures over encoded data cannot be bypassed by re-encoding
    /// (DET-10).
    /// </remarks>
    public static class VarInt
    {
        /// <summary>Maximum encoded length of a 32-bit value.</summary>
        public const int MaxLength32 = 5;

        /// <summary>Maximum encoded length of a 64-bit value.</summary>
        public const int MaxLength64 = 10;

        /// <summary>Number of bytes needed to encode <paramref name="value"/>.</summary>
        public static int GetLength(ulong value)
        {
            int length = 1;
            while (value >= 0x80)
            {
                value >>= 7;
                length++;
            }

            return length;
        }

        /// <summary>Encodes <paramref name="value"/> if it fits in <paramref name="destination"/>.</summary>
        /// <returns><see langword="false"/> when the destination is too small; nothing is written then.</returns>
        public static bool TryWrite(Span<byte> destination, ulong value, out int bytesWritten)
        {
            int length = GetLength(value);
            if (destination.Length < length)
            {
                bytesWritten = 0;
                return false;
            }

            for (int i = 0; i < length - 1; i++)
            {
                destination[i] = unchecked((byte)(value | 0x80));
                value >>= 7;
            }

            destination[length - 1] = unchecked((byte)value);
            bytesWritten = length;
            return true;
        }

        /// <summary>Decodes a canonical 64-bit varint from the start of <paramref name="source"/>.</summary>
        /// <returns><see langword="false"/> for truncated, overlong or non-minimal input.</returns>
        public static bool TryRead(ReadOnlySpan<byte> source, out ulong value, out int bytesRead)
        {
            ulong result = 0;
            int limit = source.Length < MaxLength64 ? source.Length : MaxLength64;
            for (int i = 0; i < limit; i++)
            {
                byte b = source[i];
                if (i == MaxLength64 - 1 && b > 0x01)
                {
                    break; // would overflow 64 bits, or carries a continuation bit past the maximum length
                }

                result |= (ulong)(b & 0x7F) << (7 * i);
                if ((b & 0x80) == 0)
                {
                    if (b == 0 && i > 0)
                    {
                        break; // non-minimal: a trailing zero group adds nothing
                    }

                    value = result;
                    bytesRead = i + 1;
                    return true;
                }
            }

            value = 0;
            bytesRead = 0;
            return false;
        }

        /// <summary>Decodes a canonical 32-bit varint from the start of <paramref name="source"/>.</summary>
        /// <returns><see langword="false"/> for truncated, overlong, non-minimal or out-of-range input.</returns>
        public static bool TryRead32(ReadOnlySpan<byte> source, out uint value, out int bytesRead)
        {
            if (TryRead(source, out ulong wide, out bytesRead) && wide <= uint.MaxValue)
            {
                value = (uint)wide;
                return true;
            }

            value = 0;
            bytesRead = 0;
            return false;
        }

        /// <summary>Maps a signed value to an unsigned one so small magnitudes stay small (0, -1, 1, -2 → 0, 1, 2, 3).</summary>
        public static ulong ZigZagEncode(long value) => unchecked((ulong)((value << 1) ^ (value >> 63)));

        /// <summary>Inverse of <see cref="ZigZagEncode(long)"/>.</summary>
        public static long ZigZagDecode(ulong value) => unchecked((long)(value >> 1) ^ -(long)(value & 1));
    }
}
