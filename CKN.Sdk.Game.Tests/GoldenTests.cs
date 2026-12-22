using CKN.Sdk.Game.Lockstep;
using CKN.Sdk.Game.Math;
using CKN.Sdk.Game.Random;

namespace CKN.Sdk.Game.Tests;

/// <summary>
/// Golden determinism tests: a fixed workload must produce the same hash on every runtime and platform the tests run on
/// (net8.0, net9.0 and net10.0 here; Unity Mono and IL2CPP in the game's batch-mode tests). A changed value means the
/// arithmetic changed and every stored replay would break — update the constant only with a deliberate format decision.
/// </summary>
public class GoldenTests
{
    [Fact]
    public void Fixed_point_and_random_workload_hash_is_stable()
    {
        var rng = RandomStreams.Derive(0x0123456789ABCDEF, RandomStreams.SystemId("golden"), 1);
        var hash = new StateHashBuilder();
        var position = new FixedVector2(Fixed64.FromInt(1000), Fixed64.FromInt(-250));
        FixedAngle heading = FixedAngle.Zero;
        for (int tick = 0; tick < 20000; tick++)
        {
            Fixed64 a = rng.NextFixed(Fixed64.FromInt(-5000), Fixed64.FromInt(5000));
            Fixed64 b = rng.NextFixed(Fixed64.FromInt(-50), Fixed64.FromInt(50));
            Fixed64 product = a * b;
            Fixed64 quotient = b.IsZero ? Fixed64.Zero : a / b;
            Fixed64 root = FixedMath.Sqrt(Fixed64.Abs(a));
            heading += new FixedAngle(rng.NextInt(-800, 800));
            position = FixedVector2.MoveTowards(position, position + FixedVector2.FromAngle(heading, Fixed64.FromInt(10)), Fixed64.FromFraction(35, 10));
            FixedAngle bearing = FixedMath.Atan2(position.Y, position.X);
            hash.AddFixed(product).AddFixed(quotient).AddFixed(root).AddVector(position).AddAngle(bearing)
                .AddFixed(FixedMath.Sin(heading)).AddFixed(position.Length).AddInt32(rng.WeightedPick(new[] { 1, 2, 3, 4 }));
        }

        Assert.Equal(0x79DB244FEDD7B434UL, hash.ToHash());
    }

    [Fact]
    public void Lockstep_bundle_stream_hash_is_stable()
    {
        var collector = new TurnCollector(4);
        var rng = new Pcg32(7, 11);
        var hash = new StateHashBuilder();
        var sequences = new uint[4];
        for (int turn = 0; turn < 500; turn++)
        {
            for (byte slot = 0; slot < 4; slot++)
            {
                int count = rng.NextInt(0, 3);
                var commands = new CommandEnvelope[count];
                for (int i = 0; i < count; i++)
                {
                    var payload = new byte[rng.NextInt(0, 6)];
                    for (int p = 0; p < payload.Length; p++)
                    {
                        payload[p] = (byte)rng.NextInt(256);
                    }

                    commands[i] = new CommandEnvelope(slot, ++sequences[slot], turn + 2, (ushort)rng.NextInt(1, 40), payload);
                }

                collector.Submit(slot, LockstepCodec.Encode(new CommandBatch(slot, turn + 2, commands)));
            }

            hash.AddLengthPrefixed(LockstepCodec.Encode(collector.CloseTurn()));
        }

        Assert.Equal(0xB8DD6349EF239E42UL, hash.ToHash());
    }
}
