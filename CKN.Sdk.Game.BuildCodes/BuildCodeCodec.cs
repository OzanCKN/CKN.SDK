using System;
using CKN.Sdk.Primitives.Hashing;

namespace CKN.Sdk.Game.BuildCodes
{
    /// <summary>
    /// Encodes and decodes build codes of the form <c>&lt;marker&gt;-&lt;payload&gt;-&lt;check&gt;</c>, for example
    /// <c>BC1-0B7G2Z8K-3QX5</c>. The payload is an opaque binary record defined by the game; the check is the low 20 bits
    /// of a CRC-32 over the marker and the payload (four symbols). The check catches typos and truncated copies; it is
    /// <b>not</b> a security feature — every decoded payload must still be validated against the game rules.
    /// </summary>
    /// <remarks>
    /// Decoding treats the input as untrusted: it bounds the work before trimming, checks the marker, version, structure,
    /// alphabet, length and padding, and writes into a caller-provided buffer without allocating. Leading and trailing
    /// whitespace (from copy and paste) is ignored; whitespace inside the code is rejected.
    /// </remarks>
    public sealed class BuildCodeCodec
    {
        /// <summary>Number of check symbols.</summary>
        public const int CheckLength = 4;

        private const uint CheckMask = (1u << (CheckLength * 5)) - 1;
        private readonly byte[] _markerBytes;

        /// <summary>Creates a codec.</summary>
        /// <param name="options">Format options; <see cref="BuildCodeOptions.Default"/> when null.</param>
        public BuildCodeCodec(BuildCodeOptions? options = null)
        {
            Options = options ?? BuildCodeOptions.Default;
            _markerBytes = new byte[Options.Marker.Length];
            for (int i = 0; i < _markerBytes.Length; i++)
            {
                _markerBytes[i] = (byte)Options.Marker[i];
            }
        }

        /// <summary>A codec with the default format (<c>BC1</c>, 96 characters).</summary>
        public static BuildCodeCodec Default { get; } = new BuildCodeCodec();

        /// <summary>Format options.</summary>
        public BuildCodeOptions Options { get; }

        /// <summary>Largest payload in bytes.</summary>
        public int MaxPayloadBytes => Options.MaxPayloadBytes;

        /// <summary>Encodes a payload into its canonical build code.</summary>
        /// <exception cref="ArgumentException">The payload is empty or larger than <see cref="MaxPayloadBytes"/>.</exception>
        public string Encode(ReadOnlySpan<byte> payload)
        {
            if (payload.IsEmpty)
            {
                throw new ArgumentException("A build code needs a payload.", nameof(payload));
            }

            if (payload.Length > MaxPayloadBytes)
            {
                throw new ArgumentException("The payload does not fit in the configured maximum length.", nameof(payload));
            }

            string marker = Options.Marker;
            int payloadChars = CrockfordBase32.GetEncodedLength(payload.Length);
            int total = marker.Length + 1 + payloadChars + 1 + CheckLength;
            Span<char> buffer = stackalloc char[total];
            marker.AsSpan().CopyTo(buffer);
            buffer[marker.Length] = '-';
            CrockfordBase32.Encode(payload, buffer.Slice(marker.Length + 1));
            buffer[marker.Length + 1 + payloadChars] = '-';
            WriteCheck(ComputeCheck(payload), buffer.Slice(total - CheckLength));
            return new string(buffer);
        }

        /// <summary>Decodes a build code into <paramref name="payload"/> without allocating.</summary>
        /// <param name="code">Text entered or pasted by the player.</param>
        /// <param name="payload">Destination; <see cref="MaxPayloadBytes"/> bytes always suffice.</param>
        /// <param name="payloadLength">Number of payload bytes written.</param>
        public BuildCodeError TryDecode(ReadOnlySpan<char> code, Span<byte> payload, out int payloadLength)
        {
            payloadLength = 0;
            if (code.Length > Options.MaxLength * 4)
            {
                return BuildCodeError.TooLong;
            }

            code = TrimAsciiWhitespace(code);
            if (code.IsEmpty)
            {
                return BuildCodeError.Empty;
            }

            if (code.Length > Options.MaxLength)
            {
                return BuildCodeError.TooLong;
            }

            BuildCodeError error = ParseMarker(code, out int position);
            if (error != BuildCodeError.None)
            {
                return error;
            }

            int checkStart = code.Length - CheckLength;
            if (checkStart - 1 < position || code[checkStart - 1] != '-')
            {
                return BuildCodeError.InvalidStructure;
            }

            ReadOnlySpan<char> payloadText = code.Slice(position, checkStart - 1 - position);
            if (payloadText.IndexOf('-') >= 0)
            {
                return BuildCodeError.InvalidStructure;
            }

            if (payloadText.IsEmpty)
            {
                return BuildCodeError.Empty;
            }

            if (!CrockfordBase32.TryGetDecodedLength(payloadText.Length, out int byteCount))
            {
                return BuildCodeError.InvalidLength;
            }

            if (byteCount > MaxPayloadBytes)
            {
                return BuildCodeError.PayloadTooLarge;
            }

            if (payload.Length < byteCount)
            {
                return BuildCodeError.DestinationTooSmall;
            }

            uint check = 0;
            for (int i = checkStart; i < code.Length; i++)
            {
                int value = CrockfordBase32.DecodeSymbol(code[i]);
                if (value < 0)
                {
                    return BuildCodeError.InvalidCharacter;
                }

                check = (check << 5) | (uint)value;
            }

            error = CrockfordBase32.TryDecode(payloadText, payload, out int written);
            if (error != BuildCodeError.None)
            {
                return error;
            }

            if (check != ComputeCheck(payload.Slice(0, written)))
            {
                payload.Slice(0, written).Clear();
                return BuildCodeError.ChecksumMismatch;
            }

            payloadLength = written;
            return BuildCodeError.None;
        }

        /// <summary>Decodes a code and re-encodes it in canonical form (upper case, no aliases, no surrounding whitespace).</summary>
        public BuildCodeError TryNormalize(ReadOnlySpan<char> code, out string? canonical)
        {
            canonical = null;
            Span<byte> payload = stackalloc byte[MaxPayloadBytes];
            BuildCodeError error = TryDecode(code, payload, out int length);
            if (error == BuildCodeError.None)
            {
                canonical = Encode(payload.Slice(0, length));
            }

            return error;
        }

        private BuildCodeError ParseMarker(ReadOnlySpan<char> code, out int position)
        {
            position = 0;
            string letters = Options.MarkerLetters;
            if (code.Length < letters.Length)
            {
                return BuildCodeError.InvalidPrefix;
            }

            for (int i = 0; i < letters.Length; i++)
            {
                char c = code[i];
                char upper = c >= 'a' && c <= 'z' ? (char)(c - 32) : c;
                if (upper != letters[i])
                {
                    return BuildCodeError.InvalidPrefix;
                }
            }

            int index = letters.Length;
            int version = 0;
            int digits = 0;
            while (index < code.Length && code[index] >= '0' && code[index] <= '9')
            {
                if (++digits > 3)
                {
                    return BuildCodeError.UnsupportedVersion;
                }

                version = (version * 10) + (code[index] - '0');
                index++;
            }

            if (digits == 0)
            {
                return BuildCodeError.InvalidPrefix;
            }

            if (version != Options.Version || (digits > 1 && code[letters.Length] == '0'))
            {
                return BuildCodeError.UnsupportedVersion;
            }

            if (index >= code.Length || code[index] != '-')
            {
                return BuildCodeError.InvalidStructure;
            }

            position = index + 1;
            return BuildCodeError.None;
        }

        private uint ComputeCheck(ReadOnlySpan<byte> payload) => Crc32.Append(Crc32.Compute(_markerBytes), payload) & CheckMask;

        private static void WriteCheck(uint check, Span<char> destination)
        {
            for (int i = CheckLength - 1; i >= 0; i--)
            {
                destination[i] = CrockfordBase32.Alphabet[(int)(check & 31)];
                check >>= 5;
            }
        }

        private static ReadOnlySpan<char> TrimAsciiWhitespace(ReadOnlySpan<char> value)
        {
            int start = 0;
            int end = value.Length;
            while (start < end && IsAsciiWhitespace(value[start]))
            {
                start++;
            }

            while (end > start && IsAsciiWhitespace(value[end - 1]))
            {
                end--;
            }

            return value.Slice(start, end - start);
        }

        private static bool IsAsciiWhitespace(char c) => c == ' ' || c == '\t' || c == '\r' || c == '\n';
    }
}
