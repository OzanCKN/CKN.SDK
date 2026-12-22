using System;

namespace CKN.Sdk.Game.BuildCodes
{
    /// <summary>
    /// Crockford Base32 (https://www.crockford.com/base32.html): digits and upper-case letters without I, L, O and U, so
    /// codes survive reading aloud and handwriting. Encoding always produces the canonical upper-case form; decoding is
    /// case-insensitive, maps O to 0 and I/L to 1, and is strict otherwise: unknown characters, impossible lengths and
    /// non-zero padding bits are rejected, so each payload has exactly one canonical text.
    /// </summary>
    public static class CrockfordBase32
    {
        /// <summary>The 32 encoding symbols in value order.</summary>
        public const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        /// <summary>Number of characters that encode <paramref name="byteCount"/> bytes.</summary>
        public static int GetEncodedLength(int byteCount)
        {
            if (byteCount < 0 || byteCount > (int.MaxValue / 8))
            {
                throw new ArgumentOutOfRangeException(nameof(byteCount));
            }

            return ((byteCount * 8) + 4) / 5;
        }

        /// <summary>Number of bytes encoded by <paramref name="charCount"/> characters, or false when no byte count produces that length.</summary>
        public static bool TryGetDecodedLength(int charCount, out int byteCount)
        {
            byteCount = 0;
            if (charCount < 0 || charCount > (int.MaxValue / 5))
            {
                return false;
            }

            int candidate = (charCount * 5) / 8;
            if (((candidate * 8) + 4) / 5 != charCount)
            {
                return false;
            }

            byteCount = candidate;
            return true;
        }

        /// <summary>Value of a symbol (0–31), honouring case and the O/I/L aliases; −1 for anything else.</summary>
        public static int DecodeSymbol(char symbol)
        {
            if (symbol >= '0' && symbol <= '9')
            {
                return symbol - '0';
            }

            char upper = symbol >= 'a' && symbol <= 'z' ? (char)(symbol - 32) : symbol;
            switch (upper)
            {
                case 'O':
                    return 0;
                case 'I':
                case 'L':
                    return 1;
                case 'U':
                    return -1;
                default:
                    int index = upper >= 'A' && upper <= 'Z' ? Alphabet.IndexOf(upper, StringComparison.Ordinal) : -1;
                    return index;
            }
        }

        /// <summary>Encodes bytes to canonical upper-case text.</summary>
        public static string Encode(ReadOnlySpan<byte> data)
        {
            if (data.IsEmpty)
            {
                return string.Empty;
            }

            var chars = new char[GetEncodedLength(data.Length)];
            Encode(data, chars);
            return new string(chars);
        }

        /// <summary>Encodes bytes into <paramref name="destination"/> and returns the number of characters written.</summary>
        /// <exception cref="ArgumentException">The destination is too small.</exception>
        public static int Encode(ReadOnlySpan<byte> data, Span<char> destination)
        {
            int length = GetEncodedLength(data.Length);
            if (destination.Length < length)
            {
                throw new ArgumentException("The destination is too small.", nameof(destination));
            }

            int buffer = 0;
            int bits = 0;
            int written = 0;
            for (int i = 0; i < data.Length; i++)
            {
                buffer = (buffer << 8) | data[i];
                bits += 8;
                while (bits >= 5)
                {
                    bits -= 5;
                    destination[written++] = Alphabet[(buffer >> bits) & 31];
                }

                buffer &= (1 << bits) - 1;
            }

            if (bits > 0)
            {
                destination[written++] = Alphabet[(buffer << (5 - bits)) & 31];
            }

            return written;
        }

        /// <summary>Decodes text strictly into <paramref name="destination"/> without allocating.</summary>
        public static BuildCodeError TryDecode(ReadOnlySpan<char> text, Span<byte> destination, out int bytesWritten)
        {
            bytesWritten = 0;
            if (!TryGetDecodedLength(text.Length, out int byteCount))
            {
                return BuildCodeError.InvalidLength;
            }

            if (destination.Length < byteCount)
            {
                return BuildCodeError.DestinationTooSmall;
            }

            int buffer = 0;
            int bits = 0;
            int written = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int value = DecodeSymbol(text[i]);
                if (value < 0)
                {
                    return BuildCodeError.InvalidCharacter;
                }

                buffer = (buffer << 5) | value;
                bits += 5;
                if (bits >= 8)
                {
                    bits -= 8;
                    destination[written++] = (byte)(buffer >> bits);
                    buffer &= (1 << bits) - 1;
                }
            }

            if (buffer != 0)
            {
                return BuildCodeError.NonCanonicalPadding;
            }

            bytesWritten = written;
            return BuildCodeError.None;
        }
    }
}
