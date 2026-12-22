using CKN.Sdk.Game.Lockstep;

namespace CKN.Sdk.Game.Tests.Lockstep;

public class CodecTests
{
    private static readonly LockstepLimits Limits = new LockstepLimits(maxPlayers: 8, maxPayloadBytes: 64, maxCommandsPerPlayerPerTurn: 8, maxBatchBytes: 4000, maxBundleBytes: 8000, rateLimitBurstBytes: 8000);

    [Fact]
    public void Batches_round_trip_canonically()
    {
        var random = new System.Random(6001);
        for (int i = 0; i < 2000; i++)
        {
            byte slot = (byte)random.Next(0, 8);
            CommandBatch batch = LockstepTestData.RandomBatch(random, slot, random.Next(0, int.MaxValue), (uint)random.Next(0, int.MaxValue), random.Next(0, 9), 64);
            Assert.Equal(LockstepError.None, LockstepCodec.Validate(batch, Limits));
            byte[] encoded = LockstepCodec.Encode(batch);
            Assert.Equal(LockstepCodec.GetEncodedLength(batch), encoded.Length);
            Assert.Equal(LockstepError.None, LockstepCodec.TryDecode(slot, encoded, Limits, out CommandBatch? decoded));
            Assert.Equal(batch.TargetTurn, decoded!.TargetTurn);
            Assert.Equal(batch.PlayerSlot, decoded.PlayerSlot);
            Assert.Equal(batch.AsSpan().ToArray(), decoded.AsSpan().ToArray());
            Assert.Equal(encoded, LockstepCodec.Encode(decoded));
        }
    }

    [Fact]
    public void Bundles_round_trip_canonically()
    {
        var random = new System.Random(6002);
        for (int i = 0; i < 2000; i++)
        {
            TurnBundle bundle = LockstepTestData.RandomBundle(random, random.Next(0, int.MaxValue), random.Next(1, 9), 8, 64);
            byte[] encoded = LockstepCodec.Encode(bundle);
            Assert.Equal(LockstepCodec.GetEncodedLength(bundle), encoded.Length);
            Assert.Equal(LockstepError.None, LockstepCodec.TryDecode(encoded, Limits, out TurnBundle? decoded));
            Assert.True(bundle.ContentEquals(decoded));
            Assert.Equal(encoded, LockstepCodec.Encode(decoded!));
        }
    }

    [Fact]
    public void Every_truncation_and_extension_is_rejected_without_exceptions()
    {
        var random = new System.Random(6003);
        for (int i = 0; i < 300; i++)
        {
            byte[] bundle = LockstepCodec.Encode(LockstepTestData.RandomBundle(random, random.Next(0, 100000), 4, 4, 16));
            for (int length = 0; length < bundle.Length; length++)
            {
                Assert.NotEqual(LockstepError.None, LockstepCodec.TryDecode(bundle.AsSpan(0, length), Limits, out _));
            }

            Assert.Equal(LockstepError.TrailingBytes, LockstepCodec.TryDecode(bundle.Concat(new byte[] { 0 }).ToArray(), Limits, out _));

            byte[] batch = LockstepCodec.Encode(LockstepTestData.RandomBatch(random, 1, 5, 10, random.Next(0, 6), 16));
            for (int length = 0; length < batch.Length; length++)
            {
                Assert.NotEqual(LockstepError.None, LockstepCodec.TryDecode(1, batch.AsSpan(0, length), Limits, out _));
            }

            Assert.Equal(LockstepError.TrailingBytes, LockstepCodec.TryDecode(1, batch.Concat(new byte[] { 0 }).ToArray(), Limits, out _));
        }
    }

    [Fact]
    public void Mutated_input_never_throws_and_any_accepted_input_is_canonical()
    {
        var random = new System.Random(6004);
        int accepted = 0;
        for (int i = 0; i < 20000; i++)
        {
            byte[] data = LockstepCodec.Encode(LockstepTestData.RandomBundle(random, random.Next(0, 1000), 3, 3, 8));
            int flips = random.Next(1, 4);
            for (int f = 0; f < flips; f++)
            {
                data[random.Next(data.Length)] ^= (byte)(1 << random.Next(8));
            }

            if (LockstepCodec.TryDecode(data, Limits, out TurnBundle? bundle) == LockstepError.None)
            {
                accepted++;
                Assert.Equal(data, LockstepCodec.Encode(bundle!));
            }

            if (LockstepCodec.TryDecode(2, data, Limits, out CommandBatch? batch) == LockstepError.None)
            {
                Assert.Equal(data, LockstepCodec.Encode(batch!));
            }
        }

        Assert.True(accepted > 0);
    }

    [Fact]
    public void Random_garbage_never_throws()
    {
        var random = new System.Random(6005);
        for (int i = 0; i < 20000; i++)
        {
            var data = new byte[random.Next(0, 200)];
            random.NextBytes(data);
            LockstepCodec.TryDecode(data, Limits, out _);
            LockstepCodec.TryDecode(0, data, Limits, out _);
        }
    }

    [Fact]
    public void Specific_violations_are_reported_precisely()
    {
        Assert.Equal(LockstepError.UnsupportedVersion, LockstepCodec.TryDecode(new byte[] { 2, 0, 1, 0 }, Limits, out _));
        Assert.Equal(LockstepError.Malformed, LockstepCodec.TryDecode(new byte[] { 1, 0x80, 0x00, 1, 0 }, Limits, out _));
        Assert.Equal(LockstepError.InvalidInputDelay, LockstepCodec.TryDecode(new byte[] { 1, 0, 0, 0 }, Limits, out _));
        Assert.Equal(LockstepError.InvalidInputDelay, LockstepCodec.TryDecode(new byte[] { 1, 0, 17, 0 }, Limits, out _));
        Assert.Equal(LockstepError.InvalidSlot, LockstepCodec.TryDecode(new byte[] { 1, 0, 1, 1, 9, 0, 0, 0, 0 }, Limits, out _));
        Assert.Equal(LockstepError.NotCanonicalOrder, LockstepCodec.TryDecode(new byte[] { 1, 0, 1, 2, 3, 0, 0, 0, 0, 2, 0, 0, 0, 0 }, Limits, out _));
        Assert.Equal(LockstepError.NotCanonicalOrder, LockstepCodec.TryDecode(new byte[] { 1, 0, 1, 2, 3, 5, 0, 0, 0, 3, 5, 0, 0, 0 }, Limits, out _));
        Assert.Equal(LockstepError.PayloadTooLarge, LockstepCodec.TryDecode(new byte[] { 1, 0, 1, 1, 0, 0, 0, 0, 65 }, Limits, out _));
        Assert.Equal(LockstepError.InvalidTurn, LockstepCodec.TryDecode(new byte[] { 1, 0x80, 0x80, 0x80, 0x80, 0x08, 1, 0 }, Limits, out _));
        Assert.Equal(LockstepError.TooManyCommands, LockstepCodec.TryDecode(1, new byte[] { 1, 0, 9 }, Limits, out _));
        Assert.Equal(LockstepError.SequenceNotIncreasing, LockstepCodec.TryDecode(1, new byte[] { 1, 0, 2, 5, 0, 0, 0, 5, 0, 0, 0 }, Limits, out _));
        Assert.Equal(LockstepError.InvalidSlot, LockstepCodec.TryDecode(200, new byte[] { 1, 0, 0 }, Limits, out _));
        Assert.Equal(LockstepError.TooLarge, LockstepCodec.TryDecode(1, new byte[4001], Limits, out _));
        Assert.Equal(LockstepError.TooLarge, LockstepCodec.TryDecode(new byte[8001], Limits, out _));

        var perPlayerLimit = new LockstepLimits(maxPlayers: 2, maxCommandsPerPlayerPerTurn: 1);
        Assert.Equal(LockstepError.TooManyCommands, LockstepCodec.TryDecode(new byte[] { 1, 0, 1, 2, 0, 1, 0, 0, 0, 0, 2, 0, 0, 0 }, perPlayerLimit, out _));
    }

    [Fact]
    public void Client_side_validation_and_structure_checks()
    {
        var big = new CommandEnvelope(0, 1, 0, 1, new byte[65]);
        Assert.Equal(LockstepError.PayloadTooLarge, LockstepCodec.Validate(new CommandBatch(0, 0, new[] { big }), Limits));
        var many = Enumerable.Range(1, 9).Select(i => new CommandEnvelope(0, (uint)i, 0, 1, ReadOnlyMemory<byte>.Empty)).ToArray();
        Assert.Equal(LockstepError.TooManyCommands, LockstepCodec.Validate(new CommandBatch(0, 0, many), Limits));
        var tight = new LockstepLimits(maxBatchBytes: 16, maxPayloadBytes: 64);
        Assert.Equal(LockstepError.TooLarge, LockstepCodec.Validate(new CommandBatch(0, 0, new[] { new CommandEnvelope(0, 1, 0, 1, new byte[20]) }), tight));

        Assert.Throws<ArgumentException>(() => new CommandBatch(0, 0, new[] { new CommandEnvelope(1, 1, 0, 1, default) }));
        Assert.Throws<ArgumentException>(() => new CommandBatch(0, 0, new[] { new CommandEnvelope(0, 2, 0, 1, default), new CommandEnvelope(0, 2, 0, 1, default) }));
        Assert.Throws<ArgumentException>(() => new TurnBundle(3, 2, new[] { new CommandEnvelope(0, 1, 4, 1, default) }));
        Assert.Throws<ArgumentException>(() => new TurnBundle(3, 2, new[] { new CommandEnvelope(1, 1, 3, 1, default), new CommandEnvelope(0, 1, 3, 1, default) }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TurnBundle(3, 0, ReadOnlySpan<CommandEnvelope>.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LockstepLimits(maxPlayers: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LockstepLimits(maxBatchBytes: 1200, rateLimitBurstBytes: 100));

        var empty = new CommandBatch(3, 7, ReadOnlySpan<CommandEnvelope>.Empty);
        Assert.Null(empty.FirstSequence);
        Assert.Null(empty.LastSequence);
        Assert.Equal(0, empty.Count);
    }

    [Fact]
    public void Envelope_equality_compares_payload_content()
    {
        var a = new CommandEnvelope(1, 2, 3, 4, new byte[] { 1, 2 });
        var b = new CommandEnvelope(1, 2, 3, 4, new byte[] { 1, 2 });
        var c = new CommandEnvelope(1, 2, 3, 4, new byte[] { 1, 3 });
        Assert.True(a == b);
        Assert.True(a != c);
        Assert.True(a.Equals((object)b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.True(CommandEnvelope.CompareCanonical(new CommandEnvelope(0, 9, 0, 0, default), new CommandEnvelope(1, 1, 0, 0, default)) < 0);
        Assert.True(CommandEnvelope.CompareCanonical(new CommandEnvelope(1, 9, 0, 0, default), new CommandEnvelope(1, 1, 0, 0, default)) > 0);
        Assert.Equal(0, CommandEnvelope.CompareCanonical(a, b));
    }
}
