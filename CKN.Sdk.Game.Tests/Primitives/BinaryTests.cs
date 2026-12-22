using CKN.Sdk.Primitives.Binary;

namespace CKN.Sdk.Game.Tests.Primitives;

public class BinaryTests
{
    [Fact]
    public void VarInt_round_trips_and_reports_lengths()
    {
        var random = new System.Random(2001);
        Span<byte> buffer = stackalloc byte[VarInt.MaxLength64];
        ulong[] edges = { 0, 1, 127, 128, 16383, 16384, uint.MaxValue, ulong.MaxValue, ulong.MaxValue - 1 };
        foreach (ulong value in edges.Concat(Enumerable.Range(0, 2000).Select(_ => (ulong)random.NextInt64() >> random.Next(0, 64))))
        {
            Assert.True(VarInt.TryWrite(buffer, value, out int written));
            Assert.Equal(VarInt.GetLength(value), written);
            Assert.True(VarInt.TryRead(buffer.Slice(0, written), out ulong read, out int consumed));
            Assert.Equal(value, read);
            Assert.Equal(written, consumed);
        }
    }

    [Theory]
    [InlineData(new byte[] { 0x80, 0x00 })]
    [InlineData(new byte[] { 0xFF, 0x80, 0x00 })]
    [InlineData(new byte[] { 0x80 })]
    [InlineData(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x02 })]
    [InlineData(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x01 })]
    public void VarInt_rejects_non_canonical_truncated_and_overlong_input(byte[] data)
    {
        Assert.False(VarInt.TryRead(data, out _, out _));
    }

    [Fact]
    public void VarInt_32_bit_reader_rejects_values_above_uint()
    {
        Span<byte> buffer = stackalloc byte[VarInt.MaxLength64];
        VarInt.TryWrite(buffer, (ulong)uint.MaxValue + 1, out int written);
        Assert.False(VarInt.TryRead32(buffer.Slice(0, written), out _, out _));
        VarInt.TryWrite(buffer, uint.MaxValue, out written);
        Assert.True(VarInt.TryRead32(buffer.Slice(0, written), out uint value, out _));
        Assert.Equal(uint.MaxValue, value);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(1L)]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    public void ZigZag_round_trips(long value)
    {
        Assert.Equal(value, VarInt.ZigZagDecode(VarInt.ZigZagEncode(value)));
    }

    [Fact]
    public void Writer_and_reader_round_trip_every_type()
    {
        var buffer = new byte[128];
        var writer = new SpanWriter(buffer);
        writer.WriteByte(0xAB);
        writer.WriteBoolean(true);
        writer.WriteInt16(-12345);
        writer.WriteUInt16(54321);
        writer.WriteInt32(int.MinValue);
        writer.WriteUInt32(uint.MaxValue);
        writer.WriteInt64(long.MinValue + 7);
        writer.WriteUInt64(ulong.MaxValue - 7);
        writer.WriteVarUInt64(300);
        writer.WriteVarInt64(-300);
        writer.WriteBytes(new byte[] { 1, 2, 3 });
        writer.WriteLengthPrefixedBytes(new byte[] { 9, 8 });
        Assert.False(writer.HasOverflowed);

        var reader = new SpanReader(writer.Written);
        Assert.True(reader.TryReadByte(out byte b) && b == 0xAB);
        Assert.True(reader.TryReadBoolean(out bool flag) && flag);
        Assert.True(reader.TryReadInt16(out short s) && s == -12345);
        Assert.True(reader.TryReadUInt16(out ushort us) && us == 54321);
        Assert.True(reader.TryReadInt32(out int i) && i == int.MinValue);
        Assert.True(reader.TryReadUInt32(out uint ui) && ui == uint.MaxValue);
        Assert.True(reader.TryReadInt64(out long l) && l == long.MinValue + 7);
        Assert.True(reader.TryReadUInt64(out ulong ul) && ul == ulong.MaxValue - 7);
        Assert.True(reader.TryReadVarUInt32(1000, out uint v) && v == 300);
        Assert.True(reader.TryReadVarInt64(out long sv) && sv == -300);
        Assert.True(reader.TryReadBytes(3, out ReadOnlySpan<byte> raw) && raw.SequenceEqual(new byte[] { 1, 2, 3 }));
        Assert.True(reader.TryReadLengthPrefixedBytes(2, out ReadOnlySpan<byte> prefixed) && prefixed.SequenceEqual(new byte[] { 9, 8 }));
        Assert.True(reader.IsAtEnd);
        Assert.False(reader.TryReadByte(out _));
    }

    [Fact]
    public void Writer_overflow_is_sticky_and_writes_nothing_partial()
    {
        var buffer = new byte[3];
        var writer = new SpanWriter(buffer);
        writer.WriteUInt16(1);
        writer.WriteInt32(5);
        Assert.True(writer.HasOverflowed);
        writer.WriteByte(1);
        Assert.True(writer.HasOverflowed);
        Assert.Equal(2, writer.Position);
    }

    [Fact]
    public void Reader_failures_do_not_advance_and_reject_invalid_values()
    {
        var reader = new SpanReader(new byte[] { 2, 0x05, 0x01 });
        Assert.False(reader.TryReadBoolean(out _));
        Assert.Equal(0, reader.Position);
        Assert.False(reader.TryReadVarUInt32(1, out _));
        Assert.Equal(0, reader.Position);
        Assert.False(reader.TryReadLengthPrefixedBytes(1, out _));
        Assert.False(reader.TryReadInt32(out _));
        Assert.Equal(0, reader.Position);
        Assert.True(reader.TryReadByte(out _));
        Assert.False(reader.TryReadLengthPrefixedBytes(10, out _));
        Assert.Equal(1, reader.Position);
        Assert.Equal(2, reader.RemainingCount);
        Assert.Equal(new byte[] { 0x05, 0x01 }, reader.Remaining.ToArray());
    }

    [Fact]
    public void Buffer_writer_grows_and_matches_span_writer()
    {
        var growing = new ByteBufferWriter(1);
        var fixedBuffer = new byte[256];
        var reference = new SpanWriter(fixedBuffer);
        for (int i = 0; i < 20; i++)
        {
            growing.WriteInt64(i * 1234567L);
            reference.WriteInt64(i * 1234567L);
            growing.WriteVarInt64(-i);
            reference.WriteVarInt64(-i);
            growing.WriteBoolean(i % 2 == 0);
            reference.WriteBoolean(i % 2 == 0);
        }

        growing.WriteInt16(-2);
        reference.WriteInt16(-2);
        growing.WriteUInt16(2);
        reference.WriteUInt16(2);
        growing.WriteInt32(-3);
        reference.WriteInt32(-3);
        growing.WriteUInt32(3);
        reference.WriteUInt32(3);
        growing.WriteUInt64(4);
        reference.WriteUInt64(4);
        growing.WriteVarUInt64(5);
        reference.WriteVarUInt64(5);
        growing.WriteBytes(new byte[] { 6 });
        reference.WriteBytes(new byte[] { 6 });
        growing.WriteLengthPrefixedBytes(new byte[] { 7, 7 });
        reference.WriteLengthPrefixedBytes(new byte[] { 7, 7 });
        Assert.Equal(reference.Written.ToArray(), growing.ToArray());
        Assert.Equal(reference.Written.Length, growing.WrittenCount);
        Assert.Equal(growing.WrittenSpan.ToArray(), growing.WrittenMemory.ToArray());

        growing.Clear();
        Assert.Equal(0, growing.WrittenCount);
        Span<byte> span = growing.GetSpan(4);
        span[0] = 42;
        growing.Advance(1);
        Assert.Equal(new byte[] { 42 }, growing.ToArray());
        Assert.Throws<ArgumentOutOfRangeException>(() => growing.Advance(-1));
        Assert.True(growing.GetMemory(10).Length >= 10);
    }
}
