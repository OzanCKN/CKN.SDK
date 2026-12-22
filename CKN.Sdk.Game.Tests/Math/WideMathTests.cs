using System.Numerics;
using CKN.Sdk.Game.Math;

namespace CKN.Sdk.Game.Tests.Math;

/// <summary>
/// Exactness tests for the 128-bit helpers behind every fixed-point division and square root. The fast algorithms
/// (two-digit long division, table-seeded Newton) are compared with <see cref="BigInteger"/> on boundaries where an
/// off-by-one would show: perfect squares and their neighbours, divisors around digit borders and the extreme values.
/// </summary>
public sealed class WideMathTests
{
    private static readonly BigInteger TwoTo64 = BigInteger.One << 64;

    [Fact]
    public void Sqrt64_MatchesBitwiseMethod_ForEveryValueBelowTwoToTheTwenty()
    {
        for (ulong value = 0; value < (1ul << 20); value++)
        {
            ulong expected = WideMath.SqrtBitwise(value);
            ulong actual = WideMath.Sqrt(value);
            if (actual != expected)
            {
                Assert.Fail("Sqrt(" + value + ") = " + actual + ", expected " + expected);
            }
        }
    }

    [Fact]
    public void Sqrt64_IsExactAroundPerfectSquares()
    {
        var random = new System.Random(64);
        for (int i = 0; i < 20000; i++)
        {
            ulong root = i switch
            {
                < 4000 => (ulong)i + 1,
                < 6000 => uint.MaxValue - (ulong)(i - 4000),
                _ => (ulong)random.NextInt64(2, uint.MaxValue),
            };

            ulong square = root * root;
            Assert.Equal(root - 1, WideMath.Sqrt(square - 1));
            Assert.Equal(root, WideMath.Sqrt(square));
            Assert.Equal(root, WideMath.Sqrt(square + (2 * root)));
        }

        Assert.Equal((ulong)uint.MaxValue, WideMath.Sqrt(ulong.MaxValue));
        Assert.Equal((ulong)uint.MaxValue, WideMath.SqrtBitwise(ulong.MaxValue));
    }

    [Fact]
    public void Sqrt64_MatchesOracle_ForRandomValuesOfEveryBitLength()
    {
        var random = new System.Random(6464);
        for (int bits = 1; bits <= 64; bits++)
        {
            for (int i = 0; i < 400; i++)
            {
                ulong value = RandomBits(random, bits);
                Assert.Equal((ulong)Oracle.IntegerSqrt(value), WideMath.Sqrt(value));
            }
        }
    }

    [Fact]
    public void SqrtSeeds_AreTightUpperBoundsForEveryBucket()
    {
        Assert.Equal(768, SqrtSeeds.Table.Length);
        for (int i = 0; i < SqrtSeeds.Table.Length; i++)
        {
            BigInteger bucketTop = (new BigInteger(i + SqrtSeeds.FirstIndex + 1) << 54) - 1;
            Assert.Equal(Oracle.IntegerSqrt(bucketTop), new BigInteger(SqrtSeeds.Table[i]));
        }
    }

    [Fact]
    public void Divide_MatchesOracle_ForRandomOperandsOfEveryDivisorLength()
    {
        var random = new System.Random(128);
        for (int bits = 1; bits <= 64; bits++)
        {
            for (int i = 0; i < 1500; i++)
            {
                ulong divisor = RandomBits(random, bits);
                ulong high = (i % 5) switch
                {
                    0 => 0,
                    1 => divisor - 1,
                    _ => RandomBelow(random, divisor),
                };
                ulong low = (i % 7) switch
                {
                    0 => 0,
                    1 => ulong.MaxValue,
                    _ => RandomBits(random, 64),
                };

                AssertDivide(high, low, divisor);
            }
        }
    }

    [Fact]
    public void Divide_IsExactForDigitBorderDivisors()
    {
        ulong[] divisors =
        {
            1, 2, 3, 0xFFFFFFFF, 0x100000000, 0x100000001, 0x7FFFFFFFFFFFFFFF, 0x8000000000000000,
            0x8000000000000001, 0x80000000FFFFFFFF, 0xFFFFFFFF00000000, 0xFFFFFFFF00000001, ulong.MaxValue - 1, ulong.MaxValue,
        };
        ulong[] lows = { 0, 1, 0xFFFFFFFF, 0x100000000, 0x8000000000000000, ulong.MaxValue - 1, ulong.MaxValue };
        foreach (ulong divisor in divisors)
        {
            ulong[] highs = { 0, 1, divisor / 2, divisor - 2, divisor - 1 };
            foreach (ulong high in highs)
            {
                if (high >= divisor)
                {
                    continue;
                }

                foreach (ulong low in lows)
                {
                    AssertDivide(high, low, divisor);
                }
            }
        }
    }

    [Fact]
    public void Sqrt128_MatchesOracle_ForRandomValuesOfEveryBitLength()
    {
        var random = new System.Random(12812);
        for (int bits = 65; bits <= 128; bits++)
        {
            for (int i = 0; i < 300; i++)
            {
                ulong high = RandomBits(random, bits - 64);
                ulong low = RandomBits(random, 64);
                AssertSqrt128(high, low);
            }
        }
    }

    [Fact]
    public void Sqrt128_IsExactAroundPerfectSquaresAndAtTheTop()
    {
        var random = new System.Random(1281);
        for (int i = 0; i < 6000; i++)
        {
            BigInteger root = i switch
            {
                < 500 => (BigInteger)uint.MaxValue + 1 + i,
                < 1000 => (BigInteger)ulong.MaxValue - (i - 500),
                _ => (BigInteger)(RandomBits(random, 33 + (i % 32)) | (1ul << 32)),
            };

            BigInteger square = root * root;
            AssertSqrt128(square - 1);
            AssertSqrt128(square);
            AssertSqrt128(square + (2 * root));
        }

        // Normalisation can push a high word below 2^62 up to the 2^64 − 2 special case.
        AssertSqrt128((1ul << 62) - 1, 3ul << 62);
        AssertSqrt128((1ul << 62) - 1, ulong.MaxValue);
        AssertSqrt128((1ul << 60) - 1, ulong.MaxValue);
        AssertSqrt128(ulong.MaxValue - 1, 0);
        AssertSqrt128(ulong.MaxValue - 1, 1);
        AssertSqrt128(ulong.MaxValue, 0);
        AssertSqrt128(ulong.MaxValue, ulong.MaxValue);
        AssertSqrt128(1, 0);
    }

    private static void AssertDivide(ulong high, ulong low, ulong divisor)
    {
        BigInteger dividend = ((BigInteger)high << 64) | low;
        BigInteger expectedQuotient = BigInteger.DivRem(dividend, divisor, out BigInteger expectedRemainder);
        ulong quotient = WideMath.Divide(high, low, divisor, out ulong remainder);
        if (quotient != expectedQuotient || remainder != expectedRemainder)
        {
            Assert.Fail("Divide(" + high + ", " + low + ", " + divisor + ") = " + quotient + " r " + remainder);
        }
    }

    private static void AssertSqrt128(BigInteger value)
    {
        Assert.InRange(value, BigInteger.Zero, (TwoTo64 * TwoTo64) - 1);
        AssertSqrt128((ulong)(value >> 64), (ulong)(value & ulong.MaxValue));
    }

    private static void AssertSqrt128(ulong high, ulong low)
    {
        BigInteger value = ((BigInteger)high << 64) | low;
        ulong actual = WideMath.Sqrt(high, low);
        BigInteger expected = Oracle.IntegerSqrt(value);
        if (actual != expected)
        {
            Assert.Fail("Sqrt(" + high + ", " + low + ") = " + actual + ", expected " + expected);
        }
    }

    private static ulong RandomBits(System.Random random, int bits)
    {
        ulong value = (ulong)random.NextInt64() ^ ((ulong)random.NextInt64() << 1);
        value = bits >= 64 ? value : value & ((1ul << bits) - 1);
        // Force the top bit so each length really is covered.
        return value | (1ul << (bits - 1));
    }

    private static ulong RandomBelow(System.Random random, ulong bound)
    {
        ulong value = (ulong)random.NextInt64() ^ ((ulong)random.NextInt64() << 1);
        return value % bound;
    }
}
