using System.Text;
using CKN.Sdk.Primitives.Hashing;

namespace CKN.Sdk.Game.Tests.Primitives;

public class HashingTests
{
    [Theory]
    [InlineData("", 0xEF46DB3751D8E999UL)]
    [InlineData("abc", 0x44BC2CF5AD770999UL)]
    public void XxHash64_matches_published_vectors(string text, ulong expected)
    {
        Assert.Equal(expected, XxHash64.Hash(Encoding.ASCII.GetBytes(text)));
    }

    [Fact]
    public void XxHash64_matches_independent_implementation_for_all_lengths_and_seeds()
    {
        var random = new System.Random(1001);
        for (int length = 0; length <= 600; length++)
        {
            var data = new byte[length];
            random.NextBytes(data);
            ulong seed = (ulong)random.NextInt64();
            Assert.Equal(System.IO.Hashing.XxHash64.HashToUInt64(data, (long)seed), XxHash64.Hash(data, seed));
        }
    }

    [Fact]
    public void XxHash64_streaming_in_random_chunks_equals_one_shot()
    {
        var random = new System.Random(1002);
        for (int iteration = 0; iteration < 200; iteration++)
        {
            var data = new byte[random.Next(0, 2000)];
            random.NextBytes(data);
            var hash = new XxHash64(7);
            int offset = 0;
            while (offset < data.Length)
            {
                int chunk = System.Math.Min(random.Next(0, 70), data.Length - offset);
                hash.Append(data.AsSpan(offset, chunk));
                offset += chunk;
            }

            Assert.Equal(XxHash64.Hash(data, 7), hash.GetCurrentHash());
            Assert.Equal((ulong)data.Length, hash.Length);
        }
    }

    [Fact]
    public void XxHash64_typed_appends_are_little_endian_bytes()
    {
        var typed = new XxHash64();
        typed.AppendByte(0x01);
        typed.AppendBoolean(true);
        typed.AppendInt32(-2);
        typed.AppendUInt32(0xA1B2C3D4);
        typed.AppendInt64(long.MinValue);
        typed.AppendUInt64(0x0102030405060708);

        var bytes = new List<byte> { 0x01, 0x01 };
        bytes.AddRange(BitConverter.GetBytes(-2));
        bytes.AddRange(BitConverter.GetBytes(0xA1B2C3D4));
        bytes.AddRange(BitConverter.GetBytes(long.MinValue));
        bytes.AddRange(BitConverter.GetBytes(0x0102030405060708UL));
        Assert.True(BitConverter.IsLittleEndian);
        Assert.Equal(XxHash64.Hash(bytes.ToArray()), typed.GetCurrentHash());

        typed.Reset();
        Assert.Equal(XxHash64.Hash(ReadOnlySpan<byte>.Empty), typed.GetCurrentHash());
    }

    [Fact]
    public void Crc32_matches_check_value_and_independent_implementation()
    {
        Assert.Equal(0xCBF43926u, Crc32.Compute(Encoding.ASCII.GetBytes("123456789")));
        var random = new System.Random(1003);
        for (int length = 0; length < 300; length++)
        {
            var data = new byte[length];
            random.NextBytes(data);
            Assert.Equal(System.IO.Hashing.Crc32.HashToUInt32(data), Crc32.Compute(data));
            int split = length / 3;
            Assert.Equal(Crc32.Compute(data), Crc32.Append(Crc32.Compute(data.AsSpan(0, split)), data.AsSpan(split)));
        }
    }

    [Fact]
    public void Fnv1a_matches_published_vectors()
    {
        Assert.Equal(0x811C9DC5u, Fnv1a.Hash32(ReadOnlySpan<byte>.Empty));
        Assert.Equal(0xE40C292Cu, Fnv1a.Hash32(Encoding.ASCII.GetBytes("a")));
        Assert.Equal(0xCBF29CE484222325UL, Fnv1a.Hash64(ReadOnlySpan<byte>.Empty));
        Assert.Equal(0xAF63DC4C8601EC8CUL, Fnv1a.Hash64(Encoding.ASCII.GetBytes("a")));
    }

    [Fact]
    public void Fnv1a_text_overload_hashes_utf16_little_endian_code_units()
    {
        const string text = "Ünit-ß-42";
        byte[] utf16 = Encoding.Unicode.GetBytes(text);
        Assert.Equal(Fnv1a.Hash32(utf16), Fnv1a.Hash32(text.AsSpan()));
        Assert.Equal(Fnv1a.Hash64(utf16), Fnv1a.Hash64(text.AsSpan()));
        Assert.Equal(Fnv1a.Hash32(utf16), Fnv1a.Append32(Fnv1a.Append32(Fnv1a.OffsetBasis32, utf16.AsSpan(0, 4)), utf16.AsSpan(4)));
        Assert.Equal(Fnv1a.Hash64(utf16), Fnv1a.Append64(Fnv1a.Append64(Fnv1a.OffsetBasis64, utf16.AsSpan(0, 4)), utf16.AsSpan(4)));
    }
}
