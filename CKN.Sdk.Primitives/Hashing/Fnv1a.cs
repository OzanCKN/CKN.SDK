using System;

namespace CKN.Sdk.Primitives.Hashing
{
    /// <summary>
    /// FNV-1a hashes (32 and 64 bit). Fast, tiny and stable across processes and runtimes, unlike
    /// <c>string.GetHashCode()</c>, which .NET randomizes per process (DET-07).
    /// </summary>
    /// <remarks>
    /// Use FNV-1a for short keys (identifiers, names). Use <see cref="XxHash64"/> for large buffers and state hashes.
    /// Neither is a cryptographic hash: never use them where an attacker benefits from a collision.
    /// Character overloads hash the UTF-16 code units as little-endian byte pairs, so
    /// <c>Hash32("ab".AsSpan())</c> equals <c>Hash32(new byte[] { 0x61, 0, 0x62, 0 })</c> on every platform.
    /// </remarks>
    public static class Fnv1a
    {
        /// <summary>FNV-1a 32-bit offset basis.</summary>
        public const uint OffsetBasis32 = 2166136261u;

        /// <summary>FNV-1a 32-bit prime.</summary>
        public const uint Prime32 = 16777619u;

        /// <summary>FNV-1a 64-bit offset basis.</summary>
        public const ulong OffsetBasis64 = 14695981039346656037ul;

        /// <summary>FNV-1a 64-bit prime.</summary>
        public const ulong Prime64 = 1099511628211ul;

        /// <summary>Computes the 32-bit FNV-1a hash of <paramref name="data"/>.</summary>
        public static uint Hash32(ReadOnlySpan<byte> data) => Append32(OffsetBasis32, data);

        /// <summary>Computes the 32-bit FNV-1a hash of the UTF-16 code units of <paramref name="text"/> (little-endian).</summary>
        public static uint Hash32(ReadOnlySpan<char> text)
        {
            uint hash = OffsetBasis32;
            foreach (char c in text)
            {
                hash = (hash ^ (byte)c) * Prime32;
                hash = (hash ^ (byte)(c >> 8)) * Prime32;
            }

            return hash;
        }

        /// <summary>Continues a 32-bit FNV-1a hash with more bytes.</summary>
        /// <param name="hash">The hash so far; start with <see cref="OffsetBasis32"/>.</param>
        /// <param name="data">Bytes to add.</param>
        public static uint Append32(uint hash, ReadOnlySpan<byte> data)
        {
            foreach (byte b in data)
            {
                hash = (hash ^ b) * Prime32;
            }

            return hash;
        }

        /// <summary>Computes the 64-bit FNV-1a hash of <paramref name="data"/>.</summary>
        public static ulong Hash64(ReadOnlySpan<byte> data) => Append64(OffsetBasis64, data);

        /// <summary>Computes the 64-bit FNV-1a hash of the UTF-16 code units of <paramref name="text"/> (little-endian).</summary>
        public static ulong Hash64(ReadOnlySpan<char> text)
        {
            ulong hash = OffsetBasis64;
            foreach (char c in text)
            {
                hash = (hash ^ (byte)c) * Prime64;
                hash = (hash ^ (byte)(c >> 8)) * Prime64;
            }

            return hash;
        }

        /// <summary>Continues a 64-bit FNV-1a hash with more bytes.</summary>
        /// <param name="hash">The hash so far; start with <see cref="OffsetBasis64"/>.</param>
        /// <param name="data">Bytes to add.</param>
        public static ulong Append64(ulong hash, ReadOnlySpan<byte> data)
        {
            foreach (byte b in data)
            {
                hash = (hash ^ b) * Prime64;
            }

            return hash;
        }
    }
}
