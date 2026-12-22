namespace CKN.Sdk.Game.Math
{
    /// <summary>
    /// Upper-bound seeds for <see cref="WideMath.Sqrt(ulong)"/>. Kept in its own class so the one-time table build does not
    /// add a type-initialisation check to every other <see cref="WideMath"/> member.
    /// </summary>
    internal static class SqrtSeeds
    {
        /// <summary>Smallest table index: a value normalised to [2^62, 2^64) has its top ten bits in [256, 1024).</summary>
        internal const int FirstIndex = 256;

        /// <summary>
        /// Entry <c>i − 256</c> is ⌊√((i + 1) · 2^54 − 1)⌋ for i in [256, 1024): the largest integer root of any normalised
        /// value whose top ten bits equal i, so it is always an upper bound for the floor root of that bucket.
        /// </summary>
        /// <remarks>Built with integer arithmetic only, so every platform computes the same table.</remarks>
        internal static readonly uint[] Table = Build();

        private static uint[] Build()
        {
            var table = new uint[1024 - FirstIndex];
            for (int i = 0; i < table.Length; i++)
            {
                // For the last bucket (i + 1) · 2^54 is 2^64, which wraps to 0, and 0 − 1 is the intended 2^64 − 1.
                ulong bucketTop = unchecked(((ulong)(i + FirstIndex + 1) << 54) - 1);
                table[i] = (uint)WideMath.SqrtBitwise(bucketTop);
            }

            return table;
        }
    }
}
