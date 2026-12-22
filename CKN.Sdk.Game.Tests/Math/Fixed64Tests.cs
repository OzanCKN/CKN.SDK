using System.Numerics;
using CKN.Sdk.Game.Math;

namespace CKN.Sdk.Game.Tests.Math;

public class Fixed64Tests
{
    [Fact]
    public void Multiplication_matches_exact_rounding_half_away_from_zero()
    {
        var random = new System.Random(4001);
        int checkedCount = 0;
        for (int i = 0; i < 200000; i++)
        {
            long a = Oracle.RandomRaw(random);
            long b = Oracle.RandomRaw(random);
            BigInteger expected = Oracle.Multiply(a, b);
            Fixed64 actual = Fixed64.FromRaw(a) * Fixed64.FromRaw(b);
            if (Oracle.FitsInt64(expected))
            {
                Assert.Equal((long)expected, actual.RawValue);
                checkedCount++;
            }
        }

        Assert.True(checkedCount > 50000);
    }

    [Fact]
    public void Division_matches_exact_rounding_half_away_from_zero()
    {
        var random = new System.Random(4002);
        int checkedCount = 0;
        for (int i = 0; i < 200000; i++)
        {
            long a = Oracle.RandomRaw(random);
            long b = Oracle.RandomRaw(random);
            if (b == 0)
            {
                continue;
            }

            BigInteger expected = Oracle.Divide(a, b);
            if (Oracle.FitsInt64(expected))
            {
                Assert.Equal((long)expected, (Fixed64.FromRaw(a) / Fixed64.FromRaw(b)).RawValue);
                checkedCount++;
            }
        }

        Assert.True(checkedCount > 50000);
        Assert.Throws<DivideByZeroException>(() => Fixed64.One / Fixed64.Zero);
        Assert.Throws<DivideByZeroException>(() => Fixed64.One / 0);
    }

    [Fact]
    public void Integer_operands_and_multiply_divide_round_once()
    {
        var random = new System.Random(4003);
        for (int i = 0; i < 20000; i++)
        {
            long raw = random.NextInt64(-(1L << 40), 1L << 40);
            int factor = random.Next(-100000, 100000);
            Assert.Equal(raw * factor, (Fixed64.FromRaw(raw) * factor).RawValue);
            Assert.Equal(raw * factor, (factor * Fixed64.FromRaw(raw)).RawValue);
            if (factor != 0)
            {
                Assert.Equal((long)Oracle.DivideRoundHalfAwayFromZero(raw, factor), (Fixed64.FromRaw(raw) / factor).RawValue);
                long divisor = random.NextInt64(1, 1L << 30);
                Assert.Equal((long)Oracle.DivideRoundHalfAwayFromZero((BigInteger)raw * factor, divisor), Fixed64.MultiplyDivide(Fixed64.FromRaw(raw), factor, divisor).RawValue);
            }
        }
    }

    [Fact]
    public void Addition_subtraction_and_negation_wrap_like_two_complement()
    {
        Fixed64 max = Fixed64.MaxValue;
        Assert.Equal(Fixed64.MinValue, max + Fixed64.Epsilon);
        Assert.Equal(Fixed64.MaxValue, Fixed64.MinValue - Fixed64.Epsilon);
        Assert.False(Fixed64.TryAdd(max, Fixed64.Epsilon, out _));
        Assert.True(Fixed64.TryAdd(Fixed64.One, Fixed64.One, out Fixed64 two) && two == 2);
        Assert.False(Fixed64.TryMultiply(Fixed64.FromInt(1L << 40), Fixed64.FromInt(1L << 40), out _));
        Assert.True(Fixed64.TryMultiply(Fixed64.FromInt(3), Fixed64.Half, out Fixed64 product) && product == Fixed64.FromFraction(3, 2));
        Assert.Equal(-Fixed64.One, Fixed64.MinusOne);
        Assert.Equal(Fixed64.One, +Fixed64.One);
    }

    [Fact]
    public void Construction_is_exact_and_range_checked()
    {
        Assert.Equal(65536L, Fixed64.One.RawValue);
        Assert.Equal(32768L, Fixed64.Half.RawValue);
        Assert.Equal(1L, Fixed64.Epsilon.RawValue);
        Assert.Equal(21845L, Fixed64.FromFraction(1, 3).RawValue);
        Assert.Equal(-21845L, Fixed64.FromFraction(-1, 3).RawValue);
        Assert.Equal(43691L, Fixed64.FromFraction(2, 3).RawValue);
        Assert.Equal(205887L, Fixed64.Pi.RawValue);
        Assert.Equal(411775L, Fixed64.TwoPi.RawValue);
        Assert.Equal(102944L, Fixed64.HalfPi.RawValue);
        Assert.Equal(Fixed64.MaxInteger << 16, Fixed64.FromInt(Fixed64.MaxInteger).RawValue);
        Assert.Throws<ArgumentOutOfRangeException>(() => Fixed64.FromInt(Fixed64.MaxInteger + 1));
        Assert.Throws<DivideByZeroException>(() => Fixed64.FromFraction(1, 0));
        Fixed64 implicitValue = 7;
        Assert.Equal(Fixed64.FromInt(7), implicitValue);
    }

    [Theory]
    [InlineData(2.5, 2, 3, 3, 2)]
    [InlineData(-2.5, -3, -2, -3, -2)]
    [InlineData(2.4, 2, 3, 2, 2)]
    [InlineData(-2.4, -3, -2, -2, -2)]
    [InlineData(7.0, 7, 7, 7, 7)]
    [InlineData(-0.5, -1, 0, -1, 0)]
    public void Rounding_functions(double input, int floor, int ceiling, int round, int truncate)
    {
        Fixed64 value = FixedConvert.FromDouble(input);
        Assert.Equal(floor, value.FloorToInt());
        Assert.Equal(ceiling, value.CeilingToInt());
        Assert.Equal(round, value.RoundToInt());
        Assert.Equal(truncate, value.TruncateToInt());
        Assert.Equal(Fixed64.FromInt(floor), Fixed64.Floor(value));
        Assert.Equal(Fixed64.FromInt(ceiling), Fixed64.Ceiling(value));
        Assert.Equal(Fixed64.FromInt(round), Fixed64.Round(value));
        Assert.Equal(Fixed64.FromInt(truncate), Fixed64.Truncate(value));
        Assert.Equal(floor, value.FloorToLong());
    }

    [Fact]
    public void Remainder_follows_dividend_sign_and_handles_minus_one()
    {
        Assert.Equal(Fixed64.FromFraction(3, 2), Fixed64.FromFraction(11, 2) % 2);
        Assert.Equal(Fixed64.FromFraction(-3, 2), Fixed64.FromFraction(-11, 2) % 2);
        Assert.Equal(Fixed64.Zero, Fixed64.MinValue % Fixed64.FromRaw(-1));
        Assert.Throws<DivideByZeroException>(() => Fixed64.One % Fixed64.Zero);
    }

    [Fact]
    public void Helpers_behave()
    {
        Assert.Equal(Fixed64.FromInt(3), Fixed64.Abs(Fixed64.FromInt(-3)));
        Assert.Equal(-1, Fixed64.Sign(Fixed64.FromInt(-3)));
        Assert.Equal(0, Fixed64.Sign(Fixed64.Zero));
        Assert.Equal(1, Fixed64.Sign(Fixed64.Epsilon));
        Assert.Equal(Fixed64.One, Fixed64.Min(Fixed64.One, 2));
        Assert.Equal((Fixed64)2, Fixed64.Max(Fixed64.One, 2));
        Assert.Equal(Fixed64.One, Fixed64.Clamp(5, 0, 1));
        Assert.Equal(Fixed64.Zero, Fixed64.Clamp(-5, 0, 1));
        Assert.Equal(Fixed64.Half, Fixed64.Clamp01(Fixed64.Half));
        Assert.Equal(Fixed64.One, Fixed64.Clamp01(3));
        Assert.Equal((Fixed64)15, Fixed64.Lerp(10, 20, Fixed64.Half));
        Assert.True(Fixed64.MinusOne.IsNegative);
        Assert.True(Fixed64.Zero.IsZero);
        Assert.True(Fixed64.One > Fixed64.Half && Fixed64.Half < Fixed64.One && Fixed64.One >= Fixed64.One && Fixed64.Half <= Fixed64.One);
        Assert.Equal(1, Fixed64.One.CompareTo(Fixed64.Half));
        Assert.True(Fixed64.One.Equals((object)Fixed64.FromInt(1)));
        Assert.Equal(Fixed64.One.GetHashCode(), Fixed64.FromInt(1).GetHashCode());
    }

    [Fact]
    public void ToString_is_exact_and_parse_round_trips()
    {
        var random = new System.Random(4004);
        for (int i = 0; i < 20000; i++)
        {
            var value = Fixed64.FromRaw(Oracle.RandomRaw(random));
            string text = value.ToString();
            Assert.True(Fixed64.TryParse(text, out Fixed64 parsed), text);
            Assert.Equal(value, parsed);
        }

        Assert.Equal("1.5", Fixed64.FromFraction(3, 2).ToString());
        Assert.Equal("-0.5", (-Fixed64.Half).ToString());
        Assert.Equal("0", Fixed64.Zero.ToString());
        Assert.Equal("3.14", Fixed64.Pi.ToString(2));
        Assert.Equal("-1.50", Fixed64.FromFraction(-3, 2).ToString(2));
        Assert.Equal("2", Fixed64.FromFraction(199, 100).ToString(0));
        Assert.Equal(Fixed64.FromFraction(3, 2), Fixed64.Parse("1.5"));
        Assert.Equal(Fixed64.FromFraction(-1, 4), Fixed64.Parse("-0.25"));
        Assert.Equal(Fixed64.FromInt(42), Fixed64.Parse("+42"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData(".")]
    [InlineData("1.2.3")]
    [InlineData("abc")]
    [InlineData("1e5")]
    [InlineData(" 1")]
    [InlineData("1 ")]
    [InlineData("1,5")]
    [InlineData("140737488355328")]
    [InlineData("0.1234567890123456789")]
    public void TryParse_rejects_invalid_text(string text)
    {
        Assert.False(Fixed64.TryParse(text, out _));
        Assert.Throws<FormatException>(() => Fixed64.Parse(text));
    }
}
