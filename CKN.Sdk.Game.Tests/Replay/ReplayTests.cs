using System.Security.Cryptography;
using CKN.Sdk.Game.Lockstep;
using CKN.Sdk.Game.Replay;
using CKN.Sdk.Game.Replay.Cryptography;
using static CKN.Sdk.Game.Tests.Replay.ReplayTestData;

namespace CKN.Sdk.Game.Tests.Replay;

public class ReplayTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Replays_round_trip_with_every_record_kind(bool compress)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        byte[] keyframe = Enumerable.Range(0, 5000).Select(i => (byte)(i * 7)).ToArray();
        byte[] data = Write(120, compress, key, keyframe: keyframe);

        Assert.Equal(ReplayError.None, ReplayReader.TryOpen(new MemoryStream(data), out ReplayReader? reader));
        using (reader)
        {
            Assert.Equal("ckn-test", reader!.Header.GameId);
            Assert.Equal("1.2.3+abc", reader.Header.GameBuild);
            Assert.Equal(0xDEADBEEF12345678UL, reader.Header.Seed);
            Assert.Equal(100, reader.Header.TurnMilliseconds);
            Assert.Equal(2, reader.Header.PlayerCount);
            Assert.Equal(1798000000000L, reader.Header.CreatedUnixMilliseconds);
            Assert.Equal(new byte[] { 1, 2, 3, 4 }, reader.Header.GameData.ToArray());
            Assert.Equal(Header().SimulationHash.ToArray(), reader.Header.SimulationHash.ToArray());
            Assert.Equal(Header().RulesHash.ToArray(), reader.Header.RulesHash.ToArray());

            var random = new System.Random(1);
            int bundles = 0;
            int checkpoints = 0;
            int keyframes = 0;
            ReplayRecord? record;
            while (reader.TryReadNext(out record) == ReplayError.None && record!.Kind != ReplayRecordKind.End)
            {
                switch (record.Kind)
                {
                    case ReplayRecordKind.Bundle:
                        TurnBundle expected = Lockstep.LockstepTestData.RandomBundle(random, bundles, 2, 2, 8);
                        Assert.True(expected.ContentEquals(record.Bundle));
                        Assert.Equal(bundles, record.Turn);
                        bundles++;
                        if ((bundles - 1) % 10 == 9)
                        {
                            random.NextInt64();
                        }

                        break;
                    case ReplayRecordKind.Checkpoint:
                        checkpoints++;
                        Assert.Equal(record.Turn, record.Checksum.Turn);
                        break;
                    case ReplayRecordKind.Keyframe:
                        keyframes++;
                        Assert.Equal(keyframe, record.Data.ToArray());
                        Assert.Equal(60, record.Turn);
                        break;
                    case ReplayRecordKind.Footer:
                        Assert.Equal(120, record.Footer!.TurnCount);
                        Assert.Equal(3, record.Footer.EndReason);
                        Assert.Equal(new byte[] { 7, 7 }, record.Footer.Result.ToArray());
                        break;
                    case ReplayRecordKind.Signature:
                        Assert.Equal(64, record.Data.Length);
                        break;
                }
            }

            Assert.Equal(ReplayRecordKind.End, record!.Kind);
            Assert.Equal(120, bundles);
            Assert.Equal(12, checkpoints);
            Assert.Equal(1, keyframes);
            Assert.Equal(120, reader.TurnCount);
            Assert.True(reader.HasSignature);
            Assert.Equal(32, reader.Digest.Length);
            Assert.True(reader.VerifySignature(ReplaySignature.ExportPublicKey(key)));
            using var otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            Assert.False(reader.VerifySignature(ReplaySignature.ExportPublicKey(otherKey)));
            Assert.Equal(ReplayError.None, reader.TryReadNext(out record));
            Assert.Equal(ReplayRecordKind.End, record!.Kind);
        }
    }

    [Fact]
    public void Digest_is_independent_of_compression()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        byte[] compressed = Write(30, true, key);
        byte[] plain = Write(30, false, key);
        Assert.True(compressed.Length < plain.Length);
        ReplayReader.TryOpen(new MemoryStream(compressed), out ReplayReader? a);
        ReplayReader.TryOpen(new MemoryStream(plain), out ReplayReader? b);
        using (a)
        using (b)
        {
            while (a!.TryReadNext(out ReplayRecord? ra) == ReplayError.None && ra!.Kind != ReplayRecordKind.End)
            {
            }

            while (b!.TryReadNext(out ReplayRecord? rb) == ReplayError.None && rb!.Kind != ReplayRecordKind.End)
            {
            }

            Assert.Equal(a.Digest.ToArray(), b.Digest.ToArray());
            Assert.True(a.VerifySignature(ReplaySignature.ExportPublicKey(key)));
        }
    }

    [Fact]
    public void Every_truncation_of_an_uncompressed_replay_is_rejected()
    {
        byte[] data = Write(25, compress: false);
        Assert.Equal(ReplayError.None, ReadAll(data));
        for (int length = 0; length < data.Length; length++)
        {
            Assert.NotEqual(ReplayError.None, ReadAll(data.AsSpan(0, length).ToArray()));
        }
    }

    [Fact]
    public void Truncated_or_corrupted_compressed_replays_never_throw()
    {
        // Deflate does not require its end-of-stream marker, so cutting only the last few bytes can still yield the complete,
        // validated record stream; anything shorter must fail, and nothing may throw.
        byte[] data = Write(40, compress: true);
        for (int length = 0; length < data.Length; length++)
        {
            ReplayError error = ReadAll(data.AsSpan(0, length).ToArray());
            if (length < data.Length - 16)
            {
                Assert.NotEqual(ReplayError.None, error);
            }
        }

        var random = new System.Random(7001);
        for (int i = 0; i < 2000; i++)
        {
            byte[] mutated = (byte[])data.Clone();
            mutated[random.Next(7, mutated.Length)] ^= (byte)(1 << random.Next(8));
            ReadAll(mutated);
        }
    }

    [Fact]
    public void Mutated_uncompressed_replays_never_throw()
    {
        byte[] data = Write(30, compress: false);
        var random = new System.Random(7002);
        for (int i = 0; i < 5000; i++)
        {
            byte[] mutated = (byte[])data.Clone();
            for (int f = random.Next(1, 4); f > 0; f--)
            {
                mutated[random.Next(mutated.Length)] ^= (byte)(1 << random.Next(8));
            }

            ReadAll(mutated);
        }
    }

    [Fact]
    public void Preamble_errors_are_reported()
    {
        byte[] data = Write(1, compress: false);
        byte[] badMagic = (byte[])data.Clone();
        badMagic[0] = (byte)'X';
        Assert.Equal(ReplayError.BadMagic, ReadAll(badMagic));
        byte[] badVersion = (byte[])data.Clone();
        badVersion[4] = 2;
        Assert.Equal(ReplayError.UnsupportedVersion, ReadAll(badVersion));
        byte[] badCompression = (byte[])data.Clone();
        badCompression[6] = 9;
        Assert.Equal(ReplayError.UnsupportedCompression, ReadAll(badCompression));
        Assert.Equal(ReplayError.Truncated, ReadAll(new byte[] { (byte)'C', (byte)'K' }));
    }

    [Fact]
    public void Size_limits_stop_large_files_and_decompression_bombs()
    {
        byte[] bomb = Write(2, compress: true, keyframe: new byte[8 * 1024 * 1024]);
        Assert.True(bomb.Length < 64 * 1024);
        Assert.Equal(ReplayError.None, ReadAll(bomb));
        Assert.Equal(ReplayError.TooLarge, ReadAll(bomb, new ReplayLimits(maxDecompressedBytes: 1024 * 1024)));
        Assert.Equal(ReplayError.TooLarge, ReadAll(bomb, new ReplayLimits(maxKeyframeBytes: 1024)));

        byte[] plain = Write(50, compress: false);
        Assert.Equal(ReplayError.TooLarge, ReadAll(plain, new ReplayLimits(maxFileBytes: plain.Length - 10)));
        Assert.Equal(ReplayError.None, ReadAll(plain, new ReplayLimits(maxFileBytes: plain.Length)));
        Assert.Equal(ReplayError.TooManyTurns, ReadAll(plain, new ReplayLimits(maxTurns: 49)));
    }

    [Fact]
    public void Record_order_and_content_rules_are_enforced()
    {
        byte[] start = PreambleAndHeader();
        byte[] bundle0 = Record(2, BundlePayload(0));
        byte[] bundle1 = Record(2, BundlePayload(1));
        byte[] footer1 = Record(5, FooterPayload(1));

        Assert.Equal(ReplayError.None, ReadAll(Concat(start, bundle0, footer1)));
        Assert.Equal(ReplayError.None, ReadAll(Concat(start, bundle0, footer1, Record(6, new byte[64]))));
        Assert.Equal(ReplayError.Truncated, ReadAll(Concat(start, bundle0)));
        Assert.Equal(ReplayError.TurnNotSequential, ReadAll(Concat(start, bundle1)));
        Assert.Equal(ReplayError.FooterMismatch, ReadAll(Concat(start, Record(5, FooterPayload(1)))));
        Assert.Equal(ReplayError.UnexpectedRecord, ReadAll(Concat(start, bundle0, footer1, bundle1)));
        Assert.Equal(ReplayError.UnexpectedRecord, ReadAll(Concat(start, start.Skip(7).ToArray())));
        Assert.Equal(ReplayError.UnexpectedRecord, ReadAll(Concat(start, bundle0, Record(6, new byte[64]))));
        Assert.Equal(ReplayError.UnexpectedRecord, ReadAll(Concat(start, bundle0, footer1, Record(6, new byte[64]), Record(6, new byte[64]))));
        Assert.Equal(ReplayError.UnknownRecord, ReadAll(Concat(start, Record(9, new byte[1]))));
        Assert.Equal(ReplayError.OutOfOrder, ReadAll(Concat(start, Record(3, new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }))));
        Assert.Equal(ReplayError.OutOfOrder, ReadAll(Concat(start, bundle0, Record(3, new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }), Record(3, new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }))));
        Assert.Equal(ReplayError.TrailingBytes, ReadAll(Concat(start, bundle0, Record(3, new byte[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }))));
        Assert.Equal(ReplayError.OutOfOrder, ReadAll(Concat(start, Record(4, new byte[] { 0, 0 }))));
        Assert.Equal(ReplayError.Malformed, ReadAll(Concat(start, bundle0, footer1, Record(6, new byte[63]))));
        Assert.Equal(ReplayError.TooLarge, ReadAll(Concat(start, Record(6, new byte[65]))));
        Assert.Equal(ReplayError.Malformed, ReadAll(Concat(start, new byte[] { 2, 0x80, 0x00 })));
        Assert.Equal(ReplayError.UnexpectedRecord, ReadAll(Concat(start.Take(7).ToArray(), bundle0)));

        var outsider = new CommandEnvelope(5, 1, 0, 1, ReadOnlyMemory<byte>.Empty);
        ReplayReader.TryOpen(new MemoryStream(Concat(start, Record(2, BundlePayload(0, outsider)))), out ReplayReader? reader);
        using (reader)
        {
            Assert.Equal(ReplayError.InvalidBundle, reader!.TryReadNext(out _));
            Assert.Equal(LockstepError.InvalidSlot, reader.LastBundleError);
            Assert.Equal(ReplayError.InvalidBundle, reader.TryReadNext(out _));
        }
    }

    [Fact]
    public void Writer_enforces_order_and_state()
    {
        using var stream = new MemoryStream();
        var writer = new ReplayWriter(stream, Header(), compress: false, leaveOpen: true);
        Assert.Throws<InvalidOperationException>(() => writer.AppendBundle(new TurnBundle(1, 2, ReadOnlySpan<CommandEnvelope>.Empty)));
        Assert.Throws<InvalidOperationException>(() => writer.AppendCheckpoint(new StateChecksum(0, 1)));
        Assert.Throws<ArgumentException>(() => writer.AppendBundle(new TurnBundle(0, 2, new[] { new CommandEnvelope(3, 1, 0, 1, default) })));
        writer.AppendBundle(new TurnBundle(0, 2, ReadOnlySpan<CommandEnvelope>.Empty));
        writer.AppendCheckpoint(new StateChecksum(0, 1));
        Assert.Throws<InvalidOperationException>(() => writer.AppendCheckpoint(new StateChecksum(0, 1)));
        writer.AppendKeyframe(0, new byte[] { 1 });
        Assert.Throws<InvalidOperationException>(() => writer.AppendKeyframe(0, new byte[] { 1 }));
        Assert.Throws<InvalidOperationException>(() => writer.AppendSignature(new byte[64]));
        Assert.Throws<ArgumentException>(() => writer.Complete(new ReplayFooter(5, 0, ReadOnlySpan<byte>.Empty)));
        Assert.Equal(32, writer.Complete(new ReplayFooter(1, 0, ReadOnlySpan<byte>.Empty)).Length);
        Assert.Throws<InvalidOperationException>(() => writer.AppendBundle(new TurnBundle(1, 2, ReadOnlySpan<CommandEnvelope>.Empty)));
        Assert.Throws<ArgumentException>(() => writer.AppendSignature(new byte[10]));
        writer.Dispose();
        writer.Dispose();
        Assert.Throws<InvalidOperationException>(() => writer.AppendSignature(new byte[64]));
        Assert.True(stream.CanRead);
        Assert.Equal(ReplayError.None, ReadAll(stream.ToArray()));

        Assert.Throws<ArgumentException>(() => new ReplayHeader("bad\nid", "b", new byte[32], new byte[32], 0, 100, 2, 0, default));
        Assert.Throws<ArgumentException>(() => new ReplayHeader(new string('x', 65), "b", new byte[32], new byte[32], 0, 100, 2, 0, default));
        Assert.Throws<ArgumentException>(() => new ReplayHeader("a", "b", new byte[31], new byte[32], 0, 100, 2, 0, default));
        Assert.Throws<ArgumentException>(() => new ReplayHeader("a", "b", new byte[32], new byte[33], 0, 100, 2, 0, default));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReplayHeader("a", "b", new byte[32], new byte[32], 0, 0, 2, 0, default));
        Assert.Throws<ArgumentException>(() => new ReplayWriter(new MemoryStream(new byte[1], writable: false), Header()));
        Assert.Throws<ArgumentException>(() => new ReplayWriter(new MemoryStream(), Header(20)));
    }
}
