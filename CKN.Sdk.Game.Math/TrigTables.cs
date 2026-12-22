namespace CKN.Sdk.Game.Math
{
    /// <summary>
    /// Lookup data for sine, cosine and atan2. Built once, from integer arithmetic only, so every runtime produces
    /// the same table (DET-02). Nothing here calls <c>System.Math</c>.
    /// </summary>
    internal static class TrigTables
    {
        /// <summary>Entries per quarter turn; the angle unit is 1/65536 of a turn.</summary>
        internal const int QuarterTurn = 16384;

        /// <summary>
        /// atan(2^-i) in units of 1/2^32 turn, for CORDIC. Integer constants, computed offline as
        /// round(atan(2^-i) / (2π) · 2^32); being literals they are identical everywhere.
        /// </summary>
        internal static readonly int[] CordicAngles =
        {
            536870912, 316933406, 167458907, 85004756, 42667331, 21354465, 10679838, 5340245,
            2670163, 1335087, 667544, 333772, 166886, 83443, 41722, 20861,
            10430, 5215, 2608, 1304, 652, 326, 163, 81,
            41, 20, 10, 5, 3, 1, 1,
        };

        /// <summary>sin(k · (π/2) / 16384) as Q16, for k = 0 … 16384.</summary>
        internal static readonly int[] QuarterSine = BuildQuarterSine();

        // π/2 in Q30 (round(π/2 · 2^30)).
        private const long HalfPiQ30 = 1686629713;
        private const long OneQ30 = 1L << 30;

        private static int[] BuildQuarterSine()
        {
            var table = new int[QuarterTurn + 1];
            for (int k = 0; k <= QuarterTurn; k++)
            {
                long x = (k * HalfPiQ30) / QuarterTurn; // angle in Q30, 0 … π/2
                long xSquared = MultiplyQ30(x, x);

                // Horner form of the Taylor series up to x^15/15!:
                // sin x = x (1 − x²/(2·3) (1 − x²/(4·5) (1 − … (1 − x²/(14·15)))))
                long term = OneQ30;
                for (int n = 7; n >= 1; n--)
                {
                    long divisor = (2L * n) * ((2L * n) + 1);
                    term = OneQ30 - DivideRounded(MultiplyQ30(xSquared, term), divisor);
                }

                long sineQ30 = MultiplyQ30(x, term);
                long sineQ16 = (sineQ30 + (1L << 13)) >> 14;
                table[k] = (int)(sineQ16 < 0 ? 0 : (sineQ16 > 65536 ? 65536 : sineQ16));
            }

            // Exact endpoints: sin 0 = 0 and sin(π/2) = 1.
            table[0] = 0;
            table[QuarterTurn] = 65536;
            return table;
        }

        // Operands stay within ±2^32, so the 64-bit product cannot overflow.
        private static long MultiplyQ30(long a, long b)
        {
            long product = a * b;
            return product >= 0 ? (product + (1L << 29)) >> 30 : -((-product + (1L << 29)) >> 30);
        }

        private static long DivideRounded(long value, long divisor)
        {
            long quotient = value / divisor;
            long remainder = value - (quotient * divisor);
            if (2 * (remainder < 0 ? -remainder : remainder) >= divisor)
            {
                quotient += value < 0 ? -1 : 1;
            }

            return quotient;
        }
    }
}
