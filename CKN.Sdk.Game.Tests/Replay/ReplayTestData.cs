using System.Security.Cryptography;
using CKN.Sdk.Game.Lockstep;
using CKN.Sdk.Game.Replay;
using CKN.Sdk.Game.Tests.Lockstep;

namespace CKN.Sdk.Game.Tests.Replay;

internal static class ReplayTestData
{
    public static ReplayHeader Header(int players = 2) => new ReplayHeader(
        "ckn-test",
        "1.2.3+abc",
        Enumerable.Range(0, 32).Select(i => (byte)i).ToArray(),
        Enumerable.Range(100, 32).Select(i => (byte)i).ToArray(),
        seed: 0xDEADBEEF12345678,
        turnMilliseconds: 100,
        playerCount: players,
        createdUnixMilliseconds: 1798000000000,
        gameData: new byte[] { 1, 2, 3, 4 });

    public static byte[] Write(int turns, bool compress, ECDsa? signer = null, int seed = 1, byte[]? keyframe = null, ReplayLimits? limits = null)
    {
        var random = new System.Random(seed);
        using var stream = new MemoryStream();
        using (var writer = new ReplayWriter(stream, Header(), compress, leaveOpen: true))
        {
            for (int turn = 0; turn < turns; turn++)
            {
                writer.AppendBundle(LockstepTestData.RandomBundle(random, turn, 2, 2, 8));
                if (turn % 10 == 9)
                {
                    writer.AppendCheckpoint(new StateChecksum(turn, (ulong)random.NextInt64()));
                }

                if (keyframe != null && turn == turns / 2)
                {
                    writer.AppendKeyframe(turn, keyframe);
                }
            }

            byte[] digest = writer.Complete(new ReplayFooter(turns, 3, new byte[] { 7, 7 }));
            if (signer != null)
            {
                writer.AppendSignature(Game.Replay.Cryptography.ReplaySignature.Sign(digest, signer));
            }
        }

        return stream.ToArray();
    }

    public static ReplayError ReadAll(byte[] data, ReplayLimits? limits = null) => ReadAll(data, out _, limits);

    public static ReplayError ReadAll(byte[] data, out List<ReplayRecord> records, ReplayLimits? limits = null)
    {
        records = new List<ReplayRecord>();
        ReplayError error = ReplayReader.TryOpen(new MemoryStream(data), out ReplayReader? reader, limits);
        if (error != ReplayError.None)
        {
            return error;
        }

        using (reader)
        {
            while (true)
            {
                error = reader!.TryReadNext(out ReplayRecord? record);
                if (error != ReplayError.None)
                {
                    return error;
                }

                if (record!.Kind == ReplayRecordKind.End)
                {
                    return ReplayError.None;
                }

                records.Add(record);
            }
        }
    }

    public static byte[] Record(byte type, byte[] payload)
    {
        var bytes = new List<byte> { type };
        ulong length = (ulong)payload.Length;
        do
        {
            byte b = (byte)(length & 0x7F);
            length >>= 7;
            bytes.Add(length != 0 ? (byte)(b | 0x80) : b);
        }
        while (length != 0);
        bytes.AddRange(payload);
        return bytes.ToArray();
    }

    /// <summary>Preamble plus header record of an uncompressed replay, for hand-built record streams.</summary>
    public static byte[] PreambleAndHeader()
    {
        byte[] empty = Write(0, compress: false);
        int headerLength = empty[8] < 0x80 ? empty[8] : (empty[8] & 0x7F) | (empty[9] << 7);
        int prefix = empty[8] < 0x80 ? 2 : 3;
        return empty.Take(7 + prefix + headerLength).ToArray();
    }

    public static byte[] BundlePayload(int turn, params CommandEnvelope[] commands) => LockstepCodec.Encode(new TurnBundle(turn, 2, commands));

    public static byte[] FooterPayload(int turns) => new byte[] { (byte)turns, 0, 0 };

    public static byte[] Concat(params byte[][] parts) => parts.SelectMany(p => p).ToArray();
}
