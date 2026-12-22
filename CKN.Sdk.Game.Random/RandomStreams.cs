using System;
using System.Buffers.Binary;
using CKN.Sdk.Primitives.Hashing;

namespace CKN.Sdk.Game.Random
{
    /// <summary>
    /// Derives independent random streams from the match seed (DET-03).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Why derived streams: if every system drew from one shared generator, adding a single random call in, say, the
    /// targeting code would shift every later number in economy, AI and effects, and old replays would stop matching.
    /// With derivation each consumer gets its own stream: a change in one system cannot disturb another.
    /// </para>
    /// <para>
    /// Derivation: <c>seed = XXH64(systemId (u32 LE) ‖ tick (i64 LE), seed: matchSeed)</c>, then the stream is a
    /// <see cref="Xoshiro256StarStar"/> seeded with it. System identifiers are stable constants chosen by the game
    /// (never <c>GetHashCode</c> of a name); use <see cref="SystemId(string)"/> to derive one from a fixed name.
    /// </para>
    /// </remarks>
    public static class RandomStreams
    {
        /// <summary>Derives the 64-bit seed of the stream for (<paramref name="systemId"/>, <paramref name="tick"/>).</summary>
        public static ulong DeriveSeed(ulong matchSeed, uint systemId, long tick)
        {
            Span<byte> input = stackalloc byte[12];
            BinaryPrimitives.WriteUInt32LittleEndian(input, systemId);
            BinaryPrimitives.WriteInt64LittleEndian(input.Slice(4), tick);
            return XxHash64.Hash(input, matchSeed);
        }

        /// <summary>Creates the generator for (<paramref name="systemId"/>, <paramref name="tick"/>).</summary>
        public static Xoshiro256StarStar Derive(ulong matchSeed, uint systemId, long tick) =>
            new Xoshiro256StarStar(DeriveSeed(matchSeed, systemId, tick));

        /// <summary>A stable 32-bit system identifier from a fixed name (FNV-1a of the UTF-16 code units).</summary>
        /// <exception cref="ArgumentException"><paramref name="name"/> is null or empty.</exception>
        public static uint SystemId(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("A system name is required.", nameof(name));
            }

            return Fnv1a.Hash32(name.AsSpan());
        }
    }
}
