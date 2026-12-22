using CKN.Sdk.Game.Math;
using CKN.Sdk.Game.Random;

namespace CKN.Sdk.Game.Tests.Random;

public class RandomTests
{
    [Fact]
    public void SplitMix64_matches_reference_vectors()
    {
        var zero = new SplitMix64(0);
        Assert.Equal(0xe220a8397b1dcdafUL, zero.NextUInt64());
        Assert.Equal(0x6e789e6aa1b965f4UL, zero.NextUInt64());
        Assert.Equal(0x06c45d188009454fUL, zero.NextUInt64());

        var other = new SplitMix64(1234567);
        Assert.Equal(0x599ed017fb08fc85UL, other.NextUInt64());
        Assert.Equal(0x2c73f08458540fa5UL, other.NextUInt64());
        Assert.Equal(0x883ebce5a3f27c77UL, other.NextUInt64());
    }

    [Fact]
    public void Xoshiro256StarStar_matches_reference_vectors()
    {
        var fromState = Xoshiro256StarStar.FromState(1, 2, 3, 4);
        ulong[] expected = { 0x2d00, 0x0, 0x5a007080, 0x10e0000000009d80, 0x10e0b61ce1009d80, 0x870021ce143ad00 };
        foreach (ulong value in expected)
        {
            Assert.Equal(value, fromState.NextUInt64());
        }

        var seeded = new Xoshiro256StarStar(42);
        Assert.Equal(0x15780b2e0c2ec716UL, seeded.NextUInt64());
        Assert.Equal(0x6104d9866d113a7eUL, seeded.NextUInt64());
        Assert.Equal(0xae17533239e499a1UL, seeded.NextUInt64());
        Assert.Equal(0xecb8ad4703b360a1UL, seeded.NextUInt64());

        seeded.GetState(out ulong s0, out ulong s1, out ulong s2, out ulong s3);
        var restored = Xoshiro256StarStar.FromState(s0, s1, s2, s3);
        Assert.Equal(seeded.NextUInt64(), restored.NextUInt64());
        Assert.Throws<ArgumentException>(() => Xoshiro256StarStar.FromState(0, 0, 0, 0));
    }

    [Fact]
    public void Pcg32_matches_reference_vectors()
    {
        var pcg = new Pcg32(42, 54);
        uint[] expected = { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };
        foreach (uint value in expected)
        {
            Assert.Equal(value, pcg.NextUInt32());
        }

        var copy = Pcg32.FromState(pcg.State, pcg.Increment);
        Assert.Equal(pcg.NextUInt64(), copy.NextUInt64());
        Assert.Equal(3UL, Pcg32.FromState(1, 2).Increment);
    }

    [Fact]
    public void Bounded_integers_stay_in_range_and_are_roughly_uniform()
    {
        var rng = new Xoshiro256StarStar(7);
        var buckets = new int[10];
        for (int i = 0; i < 100000; i++)
        {
            int value = rng.NextInt(10);
            Assert.InRange(value, 0, 9);
            buckets[value]++;
            Assert.InRange(rng.NextInt(-5, 5), -5, 4);
            Assert.InRange(rng.NextLong(1L << 40), 0, (1L << 40) - 1);
        }

        double chiSquare = buckets.Sum(count => System.Math.Pow(count - 10000, 2) / 10000.0);
        Assert.True(chiSquare < 30, "chi-square " + chiSquare);
        Assert.Equal(0, rng.NextInt(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(5, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextLong(0));
    }

    [Fact]
    public void Chance_booleans_and_fixed_values()
    {
        var rng = new Pcg32(3, 5);
        int hits = 0;
        int trues = 0;
        for (int i = 0; i < 40000; i++)
        {
            if (rng.NextChance(1, 4))
            {
                hits++;
            }

            if (rng.NextBoolean())
            {
                trues++;
            }

            Fixed64 unit = rng.NextFixed01();
            Assert.True(unit >= Fixed64.Zero && unit < Fixed64.One);
            Fixed64 ranged = rng.NextFixed(Fixed64.FromInt(-3), Fixed64.FromInt(7));
            Assert.True(ranged >= Fixed64.FromInt(-3) && ranged < Fixed64.FromInt(7));
            Assert.InRange(rng.NextUInt32(), 0u, uint.MaxValue);
        }

        Assert.InRange(hits, 9400, 10600);
        Assert.InRange(trues, 19400, 20600);
        Assert.True(rng.NextChance(5, 5));
        Assert.False(rng.NextChance(0, 5));
        Assert.True(rng.NextChance(6, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextChance(-1, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextChance(1, 0));
    }

    [Fact]
    public void Shuffle_is_a_deterministic_permutation()
    {
        int[] first = Enumerable.Range(0, 100).ToArray();
        int[] second = Enumerable.Range(0, 100).ToArray();
        var a = new Xoshiro256StarStar(99);
        var b = new Xoshiro256StarStar(99);
        a.Shuffle<Xoshiro256StarStar, int>(first);
        b.Shuffle<Xoshiro256StarStar, int>(second);
        Assert.Equal(first, second);
        Assert.Equal(Enumerable.Range(0, 100), first.OrderBy(x => x));
        Assert.NotEqual(Enumerable.Range(0, 100), first);
    }

    [Fact]
    public void Weighted_pick_respects_weights_and_validates()
    {
        var rng = new Xoshiro256StarStar(11);
        var counts = new int[4];
        int[] weights = { 1, 0, 3, 6 };
        long[] longWeights = { 1, 0, 3, 6 };
        for (int i = 0; i < 50000; i++)
        {
            counts[rng.WeightedPick(weights)]++;
            Assert.NotEqual(1, rng.WeightedPick(longWeights));
        }

        Assert.Equal(0, counts[1]);
        Assert.InRange(counts[0], 4400, 5600);
        Assert.InRange(counts[2], 14000, 16000);
        Assert.InRange(counts[3], 29000, 31000);
        Assert.Throws<ArgumentException>(() => rng.WeightedPick(new int[0]));
        Assert.Throws<ArgumentException>(() => rng.WeightedPick(new[] { 0, 0 }));
        Assert.Throws<ArgumentException>(() => rng.WeightedPick(new[] { 1, -1 }));
        Assert.Throws<ArgumentException>(() => rng.WeightedPick(new[] { long.MaxValue, 1L }));
    }

    [Fact]
    public void Streams_are_derived_deterministically_per_system_and_tick()
    {
        uint movement = RandomStreams.SystemId("movement");
        uint combat = RandomStreams.SystemId("combat");
        Assert.NotEqual(movement, combat);
        Assert.Equal(RandomStreams.DeriveSeed(42, movement, 100), RandomStreams.DeriveSeed(42, movement, 100));
        Assert.NotEqual(RandomStreams.DeriveSeed(42, movement, 100), RandomStreams.DeriveSeed(42, movement, 101));
        Assert.NotEqual(RandomStreams.DeriveSeed(42, movement, 100), RandomStreams.DeriveSeed(42, combat, 100));
        Assert.NotEqual(RandomStreams.DeriveSeed(42, movement, 100), RandomStreams.DeriveSeed(43, movement, 100));

        var x = RandomStreams.Derive(42, combat, 7);
        var y = RandomStreams.Derive(42, combat, 7);
        Assert.Equal(x.NextUInt64(), y.NextUInt64());

        var bytes = new byte[12];
        BitConverter.GetBytes(combat).CopyTo(bytes, 0);
        BitConverter.GetBytes(7L).CopyTo(bytes, 4);
        Assert.Equal(System.IO.Hashing.XxHash64.HashToUInt64(bytes, 42), RandomStreams.DeriveSeed(42, combat, 7));
    }
}
