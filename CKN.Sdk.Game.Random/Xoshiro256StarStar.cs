using System;

namespace CKN.Sdk.Game.Random
{
    /// <summary>
    /// xoshiro256** 1.0 (Blackman, Vigna): the default simulation generator. Fast, 256-bit state, period 2^256 − 1,
    /// passes BigCrush; integer operations only, so identical on every runtime (DET-03).
    /// </summary>
    /// <remarks>
    /// Seed it from the match seed through <see cref="RandomStreams"/>, never from a clock. Snapshots store the four
    /// state words (<see cref="GetState"/>) and restore them with <see cref="FromState"/>.
    /// </remarks>
    public struct Xoshiro256StarStar : IRandomSource
    {
        private ulong _s0;
        private ulong _s1;
        private ulong _s2;
        private ulong _s3;

        /// <summary>Seeds the 256-bit state from a 64-bit seed with <see cref="SplitMix64"/>, as recommended by the authors.</summary>
        public Xoshiro256StarStar(ulong seed)
        {
            var mixer = new SplitMix64(seed);
            _s0 = mixer.NextUInt64();
            _s1 = mixer.NextUInt64();
            _s2 = mixer.NextUInt64();
            _s3 = mixer.NextUInt64();
        }

        /// <summary>Restores a generator from its four state words.</summary>
        /// <exception cref="ArgumentException">All four words are zero (the one invalid state).</exception>
        public static Xoshiro256StarStar FromState(ulong s0, ulong s1, ulong s2, ulong s3)
        {
            if ((s0 | s1 | s2 | s3) == 0)
            {
                throw new ArgumentException("The all-zero state is invalid for xoshiro256**.");
            }

            var generator = default(Xoshiro256StarStar);
            generator._s0 = s0;
            generator._s1 = s1;
            generator._s2 = s2;
            generator._s3 = s3;
            return generator;
        }

        /// <summary>Reads the four state words (for snapshots).</summary>
        public void GetState(out ulong s0, out ulong s1, out ulong s2, out ulong s3)
        {
            s0 = _s0;
            s1 = _s1;
            s2 = _s2;
            s3 = _s3;
        }

        /// <inheritdoc />
        public ulong NextUInt64()
        {
            unchecked
            {
                ulong result = RotateLeft(_s1 * 5, 7) * 9;
                ulong t = _s1 << 17;
                _s2 ^= _s0;
                _s3 ^= _s1;
                _s1 ^= _s2;
                _s0 ^= _s3;
                _s2 ^= t;
                _s3 = RotateLeft(_s3, 45);
                return result;
            }
        }

        private static ulong RotateLeft(ulong value, int count) => (value << count) | (value >> (64 - count));
    }
}
