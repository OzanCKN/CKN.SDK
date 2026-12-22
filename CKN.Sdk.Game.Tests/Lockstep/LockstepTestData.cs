using CKN.Sdk.Game.Lockstep;

namespace CKN.Sdk.Game.Tests.Lockstep;

internal static class LockstepTestData
{
    public static byte[] Payload(System.Random random, int maxLength)
    {
        var payload = new byte[random.Next(0, maxLength + 1)];
        random.NextBytes(payload);
        return payload;
    }

    public static CommandBatch RandomBatch(System.Random random, byte slot, int turn, uint firstSequence, int count, int maxPayload = 20)
    {
        var commands = new CommandEnvelope[count];
        uint sequence = firstSequence;
        for (int i = 0; i < count; i++)
        {
            commands[i] = new CommandEnvelope(slot, sequence, turn, (ushort)random.Next(0, 65536), Payload(random, maxPayload));
            sequence += (uint)random.Next(1, 1000);
        }

        return new CommandBatch(slot, turn, commands);
    }

    public static TurnBundle RandomBundle(System.Random random, int turn, int players, int maxPerPlayer, int maxPayload = 12)
    {
        var commands = new List<CommandEnvelope>();
        for (byte slot = 0; slot < players; slot++)
        {
            uint sequence = (uint)random.Next(0, 100000);
            int count = random.Next(0, maxPerPlayer + 1);
            for (int i = 0; i < count; i++)
            {
                commands.Add(new CommandEnvelope(slot, sequence, turn, (ushort)random.Next(0, 65536), Payload(random, maxPayload)));
                sequence += (uint)random.Next(1, 50);
            }
        }

        return new TurnBundle(turn, random.Next(1, 5), commands.ToArray());
    }

    public static byte[] EmptyBatch(int turn) => LockstepCodec.Encode(new CommandBatch(0, turn, ReadOnlySpan<CommandEnvelope>.Empty));

    public static byte[] Batch(byte slot, int turn, params (uint Sequence, int PayloadLength)[] commands)
    {
        var envelopes = commands.Select(c => new CommandEnvelope(slot, c.Sequence, turn, 1, new byte[c.PayloadLength])).ToArray();
        return LockstepCodec.Encode(new CommandBatch(slot, turn, envelopes));
    }
}
