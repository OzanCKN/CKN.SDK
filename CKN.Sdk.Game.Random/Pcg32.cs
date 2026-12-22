namespace CKN.Sdk.Game.Random
{
    /// <summary>
    /// PCG32 (PCG-XSH-RR 64/32, O'Neill): a small-state generator with selectable streams. Matches the reference
    /// <c>pcg32_srandom_r(42, 54)</c> demo output (0xA15C02B7, 0x7B47F409, …).
    /// </summary>
    /// <remarks>Use it where a compact state (16 bytes) matters, for example one generator per entity.</remarks>
    public struct Pcg32 : IRandomSource
    {
        private const ulong Multiplier = 6364136223846793005ul;

        private ulong _state;
        private ulong _increment;

        /// <summary>Seeds the generator like <c>pcg32_srandom_r(seed, sequence)</c>.</summary>
        /// <param name="seed">Starting state.</param>
        /// <param name="sequence">Stream selector; different sequences give independent streams.</param>
        public Pcg32(ulong seed, ulong sequence)
        {
            _state = 0;
            _increment = (sequence << 1) | 1;
            NextUInt32();
            _state = unchecked(_state + seed);
            NextUInt32();
        }

        /// <summary>The internal state (for snapshots).</summary>
        public ulong State => _state;

        /// <summary>The stream increment (for snapshots); always odd.</summary>
        public ulong Increment => _increment;

        /// <summary>Restores a generator from <see cref="State"/> and <see cref="Increment"/>.</summary>
        public static Pcg32 FromState(ulong state, ulong increment)
        {
            var generator = default(Pcg32);
            generator._state = state;
            generator._increment = increment | 1;
            return generator;
        }

        /// <summary>Returns the next 32-bit value.</summary>
        public uint NextUInt32()
        {
            unchecked
            {
                ulong old = _state;
                _state = (old * Multiplier) + _increment;
                uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
                int rotation = (int)(old >> 59);
                return (xorShifted >> rotation) | (xorShifted << ((-rotation) & 31));
            }
        }

        /// <summary>Returns the next 64-bit value: two 32-bit outputs, the first in the high half.</summary>
        public ulong NextUInt64()
        {
            ulong high = NextUInt32();
            return (high << 32) | NextUInt32();
        }
    }
}
