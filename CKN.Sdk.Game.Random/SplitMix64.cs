namespace CKN.Sdk.Game.Random
{
    /// <summary>
    /// SplitMix64 (Steele, Lea, Flood): a tiny generator whose main job is turning one 64-bit seed into well-mixed
    /// state for <see cref="Xoshiro256StarStar"/>. Reference: seed 0 produces 0xE220A8397B1DCDAF first.
    /// </summary>
    public struct SplitMix64 : IRandomSource
    {
        private ulong _state;

        /// <summary>Creates the generator.</summary>
        public SplitMix64(ulong seed)
        {
            _state = seed;
        }

        /// <summary>The internal state (for snapshots).</summary>
        public ulong State => _state;

        /// <inheritdoc />
        public ulong NextUInt64()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15ul;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9ul;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBul;
                return z ^ (z >> 31);
            }
        }
    }
}
