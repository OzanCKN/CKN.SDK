namespace CKN.Sdk.Game.Random
{
    /// <summary>A deterministic source of uniformly distributed 64-bit values.</summary>
    /// <remarks>
    /// Implemented by mutable structs. The helpers in <see cref="RandomExtensions"/> take the generator by reference
    /// (<c>rng.NextInt(10)</c> on a local or field), so the state advances in place and nothing is boxed.
    /// </remarks>
    public interface IRandomSource
    {
        /// <summary>Returns the next value and advances the state.</summary>
        ulong NextUInt64();
    }
}
