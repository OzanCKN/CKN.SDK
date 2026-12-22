using CKN.Sdk.Game.BuildCodes;

namespace CKN.Sdk.Game.Tests.BuildCodes;

public class BuildCodeTests
{
    private static readonly BuildCodeCodec Codec = BuildCodeCodec.Default;

    [Fact]
    public void Base32_encodes_known_values_and_round_trips()
    {
        Assert.Equal("00", CrockfordBase32.Encode(new byte[] { 0x00 }));
        Assert.Equal("ZW", CrockfordBase32.Encode(new byte[] { 0xFF }));
        Assert.Equal("CSQPYRK1", CrockfordBase32.Encode(System.Text.Encoding.ASCII.GetBytes("fooba")));
        Assert.Equal(string.Empty, CrockfordBase32.Encode(ReadOnlySpan<byte>.Empty));

        var random = new System.Random(9001);
        var buffer = new byte[200];
        for (int length = 0; length < 120; length++)
        {
            var data = new byte[length];
            random.NextBytes(data);
            string text = CrockfordBase32.Encode(data);
            Assert.Equal(CrockfordBase32.GetEncodedLength(length), text.Length);
            Assert.Equal(BuildCodeError.None, CrockfordBase32.TryDecode(text, buffer, out int written));
            Assert.Equal(data, buffer.AsSpan(0, written).ToArray());
            Assert.Equal(BuildCodeError.None, CrockfordBase32.TryDecode(text.ToLowerInvariant(), buffer, out written));
            Assert.Equal(data, buffer.AsSpan(0, written).ToArray());
        }
    }

    [Fact]
    public void Base32_decoding_is_strict()
    {
        var buffer = new byte[8];
        Assert.Equal(BuildCodeError.None, CrockfordBase32.TryDecode("zw", buffer, out _));
        Assert.Equal(0xFF, buffer[0]);
        Assert.Equal(BuildCodeError.None, CrockfordBase32.TryDecode("O0", buffer, out _));
        Assert.Equal(0x00, buffer[0]);
        Assert.Equal(1, CrockfordBase32.DecodeSymbol('I'));
        Assert.Equal(1, CrockfordBase32.DecodeSymbol('l'));
        Assert.Equal(0, CrockfordBase32.DecodeSymbol('o'));
        Assert.Equal(-1, CrockfordBase32.DecodeSymbol('U'));
        Assert.Equal(-1, CrockfordBase32.DecodeSymbol('-'));
        Assert.Equal(-1, CrockfordBase32.DecodeSymbol('é'));
        Assert.Equal(BuildCodeError.InvalidCharacter, CrockfordBase32.TryDecode("U0", buffer, out _));
        Assert.Equal(BuildCodeError.NonCanonicalPadding, CrockfordBase32.TryDecode("ZZ", buffer, out _));
        foreach (int invalidLength in new[] { 1, 3, 6, 9 })
        {
            Assert.Equal(BuildCodeError.InvalidLength, CrockfordBase32.TryDecode(new string('0', invalidLength), buffer, out _));
            Assert.False(CrockfordBase32.TryGetDecodedLength(invalidLength, out _));
        }

        Assert.Equal(BuildCodeError.DestinationTooSmall, CrockfordBase32.TryDecode("0000000000000000", new byte[2], out _));
        Assert.Throws<ArgumentException>(() => CrockfordBase32.Encode(new byte[5], new char[7]));
        Assert.Throws<ArgumentOutOfRangeException>(() => CrockfordBase32.GetEncodedLength(-1));
    }

    [Fact]
    public void Codes_round_trip_and_respect_the_length_limit()
    {
        var random = new System.Random(9002);
        Span<byte> buffer = stackalloc byte[Codec.MaxPayloadBytes];
        for (int length = 1; length <= Codec.MaxPayloadBytes; length++)
        {
            var payload = new byte[length];
            random.NextBytes(payload);
            string code = Codec.Encode(payload);
            Assert.True(code.Length <= 96, code);
            Assert.StartsWith("BC1-", code, StringComparison.Ordinal);
            Assert.Equal(BuildCodeError.None, Codec.TryDecode(code, buffer, out int written));
            Assert.Equal(payload, buffer.Slice(0, written).ToArray());
            Assert.Equal(BuildCodeError.None, Codec.TryDecode("  " + code.ToLowerInvariant() + "\r\n", buffer, out written));
            string aliased = "bc1-" + code.Substring(4).ToLowerInvariant().Replace('0', 'o').Replace('1', 'l');
            Assert.Equal(BuildCodeError.None, Codec.TryNormalize("\t" + aliased + " ", out string? normalized));
            Assert.Equal(code, normalized);
        }

        Assert.Equal(54, Codec.MaxPayloadBytes);
        Assert.Throws<ArgumentException>(() => Codec.Encode(new byte[55]));
        Assert.Throws<ArgumentException>(() => Codec.Encode(ReadOnlySpan<byte>.Empty));
    }

    [Fact]
    public void Single_symbol_errors_and_adjacent_swaps_are_detected()
    {
        var random = new System.Random(9003);
        Span<byte> buffer = stackalloc byte[Codec.MaxPayloadBytes];
        int cases = 0;
        int detected = 0;
        for (int sample = 0; sample < 30; sample++)
        {
            var payload = new byte[random.Next(4, 40)];
            random.NextBytes(payload);
            string code = Codec.Encode(payload);
            for (int position = 4; position < code.Length; position++)
            {
                if (code[position] == '-')
                {
                    continue;
                }

                foreach (char replacement in CrockfordBase32.Alphabet)
                {
                    if (replacement == code[position])
                    {
                        continue;
                    }

                    char[] chars = code.ToCharArray();
                    chars[position] = replacement;
                    cases++;
                    if (Codec.TryDecode(new string(chars), buffer, out _) != BuildCodeError.None)
                    {
                        detected++;
                    }
                }

                if (position + 1 < code.Length && code[position + 1] != '-' && code[position + 1] != code[position])
                {
                    char[] swapped = code.ToCharArray();
                    (swapped[position], swapped[position + 1]) = (swapped[position + 1], swapped[position]);
                    cases++;
                    if (Codec.TryDecode(new string(swapped), buffer, out _) != BuildCodeError.None)
                    {
                        detected++;
                    }
                }
            }
        }

        Assert.True(cases > 20000);
        Assert.Equal(cases, detected);
    }

    [Theory]
    [InlineData("", BuildCodeError.Empty)]
    [InlineData("   \t", BuildCodeError.Empty)]
    [InlineData("XC1-00-0000", BuildCodeError.InvalidPrefix)]
    [InlineData("B", BuildCodeError.InvalidPrefix)]
    [InlineData("BC-00-0000", BuildCodeError.InvalidPrefix)]
    [InlineData("BC2-00-0000", BuildCodeError.UnsupportedVersion)]
    [InlineData("BC01-00-0000", BuildCodeError.UnsupportedVersion)]
    [InlineData("BC1000-00-0000", BuildCodeError.UnsupportedVersion)]
    [InlineData("BC1_00-0000", BuildCodeError.InvalidStructure)]
    [InlineData("BC1-000000", BuildCodeError.InvalidStructure)]
    [InlineData("BC1-0-0-0000", BuildCodeError.InvalidStructure)]
    [InlineData("BC1--0000", BuildCodeError.Empty)]
    [InlineData("BC1-0 -0000", BuildCodeError.InvalidCharacter)]
    [InlineData("BC1-0U-0000", BuildCodeError.InvalidCharacter)]
    [InlineData("BC1-00-00U0", BuildCodeError.InvalidCharacter)]
    [InlineData("BC1-000-0000", BuildCodeError.InvalidLength)]
    [InlineData("BC1-0Z-0000", BuildCodeError.NonCanonicalPadding)]
    [InlineData("BC1-00-0000", BuildCodeError.ChecksumMismatch)]
    public void Invalid_codes_report_a_precise_reason(string code, BuildCodeError expected)
    {
        Span<byte> buffer = stackalloc byte[Codec.MaxPayloadBytes];
        Assert.Equal(expected, Codec.TryDecode(code, buffer, out int length));
        Assert.Equal(0, length);
        Assert.Equal(expected, Codec.TryNormalize(code, out string? normalized));
        Assert.Null(normalized);
    }

    [Fact]
    public void Length_and_destination_limits()
    {
        Span<byte> buffer = stackalloc byte[Codec.MaxPayloadBytes];
        Assert.Equal(BuildCodeError.TooLong, Codec.TryDecode(new string('0', 97), buffer, out _));
        Assert.Equal(BuildCodeError.TooLong, Codec.TryDecode(new string(' ', 385), buffer, out _));
        string code = Codec.Encode(new byte[] { 1, 2, 3, 4, 5 });
        Assert.Equal(BuildCodeError.DestinationTooSmall, Codec.TryDecode(code, new byte[4], out _));

        var small = new BuildCodeCodec(new BuildCodeOptions("TAB", 7, 24));
        Assert.Equal("TAB7", small.Options.Marker);
        Assert.Equal(8, small.MaxPayloadBytes);
        string smallCode = small.Encode(new byte[8]);
        Assert.StartsWith("TAB7-", smallCode, StringComparison.Ordinal);
        Assert.Equal(BuildCodeError.None, small.TryDecode(smallCode, buffer, out int written));
        Assert.Equal(8, written);
        Assert.Equal(BuildCodeError.InvalidPrefix, Codec.TryDecode(smallCode, buffer, out _));
        string tooBig = "TAB7-" + CrockfordBase32.Encode(new byte[9]) + "-0000";
        Assert.Equal(BuildCodeError.TooLong, small.TryDecode(tooBig, buffer, out _));

        Assert.Throws<ArgumentException>(() => new BuildCodeOptions("bc"));
        Assert.Throws<ArgumentException>(() => new BuildCodeOptions("ABCDEFGHI"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BuildCodeOptions(version: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BuildCodeOptions(maxLength: 8));
        Assert.Throws<ArgumentException>(() => new BuildCodeOptions("ABCDEFGH", 999, 16));
    }

    [Fact]
    public void Random_text_never_throws_and_accepted_text_is_canonical_after_normalisation()
    {
        var random = new System.Random(9004);
        const string alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz- \t";
        Span<byte> buffer = stackalloc byte[Codec.MaxPayloadBytes];
        for (int i = 0; i < 50000; i++)
        {
            int length = random.Next(0, 110);
            var chars = new char[length];
            for (int c = 0; c < length; c++)
            {
                chars[c] = alphabet[random.Next(alphabet.Length)];
            }

            string text = random.Next(3) == 0 ? "BC1-" + new string(chars) : new string(chars);
            if (Codec.TryDecode(text, buffer, out int written) == BuildCodeError.None)
            {
                Assert.Equal(BuildCodeError.None, Codec.TryDecode(Codec.Encode(buffer.Slice(0, written)), buffer, out _));
            }
        }
    }

    [Fact]
    public void Decoding_does_not_allocate()
    {
        string code = Codec.Encode(Enumerable.Range(0, 40).Select(i => (byte)i).ToArray());
        var buffer = new byte[Codec.MaxPayloadBytes];
        Codec.TryDecode(code, buffer, out _);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            Codec.TryDecode(code, buffer, out _);
            Codec.TryDecode("BC1-0Z-0000", buffer, out _);
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }

    [Fact]
    public void Documented_example_code_decodes()
    {
        byte[] payload = { 0x01, 0x07, 0x2A, 0x03, 0x11, 0x22, 0x33 };
        string code = Codec.Encode(payload);
        Assert.Equal("BC1-043JM0RH48SG-V7QW", code);
        var buffer = new byte[Codec.MaxPayloadBytes];
        Assert.Equal(BuildCodeError.None, Codec.TryDecode("bc1-o43jmorh48sg-v7qw", buffer, out int length));
        Assert.Equal(payload, buffer.AsSpan(0, length).ToArray());
    }
}
