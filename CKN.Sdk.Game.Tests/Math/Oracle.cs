using System.Numerics;

namespace CKN.Sdk.Game.Tests.Math;

/// <summary>Independent arbitrary-precision reference implementations used to check the fixed-point library.</summary>
internal static class Oracle
{
    public static long Wrap(BigInteger value) => unchecked((long)(ulong)(value & ulong.MaxValue));

    public static bool FitsInt64(BigInteger value) => value >= long.MinValue && value <= long.MaxValue;

    public static BigInteger DivideRoundHalfAwayFromZero(BigInteger numerator, BigInteger denominator)
    {
        BigInteger quotient = ((2 * BigInteger.Abs(numerator)) + BigInteger.Abs(denominator)) / (2 * BigInteger.Abs(denominator));
        return (numerator.Sign < 0) != (denominator.Sign < 0) ? -quotient : quotient;
    }

    public static BigInteger Multiply(long a, long b) => DivideRoundHalfAwayFromZero((BigInteger)a * b, 65536);

    public static BigInteger Divide(long a, long b) => DivideRoundHalfAwayFromZero((BigInteger)a << 16, b);

    public static BigInteger IntegerSqrt(BigInteger n)
    {
        if (n.Sign <= 0)
        {
            return BigInteger.Zero;
        }

        var x = (BigInteger)System.Math.Sqrt((double)n);
        while (x * x > n)
        {
            x--;
        }

        while ((x + 1) * (x + 1) <= n)
        {
            x++;
        }

        return x;
    }

    public static BigInteger SqrtRounded(BigInteger n)
    {
        BigInteger root = IntegerSqrt(n);
        return n - (root * root) > root ? root + 1 : root;
    }

    public static long RandomRaw(System.Random random)
    {
        switch (random.Next(5))
        {
            case 0:
                return random.Next(int.MinValue, int.MaxValue);
            case 1:
                return random.NextInt64(-(1L << 40), 1L << 40);
            case 2:
                return random.NextInt64(long.MinValue, long.MaxValue);
            case 3:
                return random.NextInt64(-(1L << 24), 1L << 24);
            default:
                return random.NextInt64(-(1L << 52), 1L << 52);
        }
    }
}
