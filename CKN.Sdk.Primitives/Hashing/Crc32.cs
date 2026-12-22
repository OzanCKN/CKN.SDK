using System;

namespace CKN.Sdk.Primitives.Hashing
{
    /// <summary>
    /// CRC-32 (IEEE 802.3, reflected polynomial 0xEDB88320), the checksum used by zlib, PNG and Ethernet. Detects
    /// typing and transmission errors; it is <b>not</b> a security mechanism.
    /// </summary>
    public static class Crc32
    {
        private const uint Polynomial = 0xEDB88320u;

        // Built once from integer arithmetic only, so the table is identical on every runtime.
        private static readonly uint[] Table = BuildTable();

        /// <summary>Computes the CRC-32 of <paramref name="data"/>. The check value of "123456789" is 0xCBF43926.</summary>
        public static uint Compute(ReadOnlySpan<byte> data) => Append(0, data);

        /// <summary>
        /// Continues a CRC-32 with more data (zlib <c>crc32(crc, buf)</c> semantics):
        /// <c>Append(Compute(a), b) == Compute(a + b)</c>.
        /// </summary>
        /// <param name="crc">CRC of the data so far; 0 for no data.</param>
        /// <param name="data">Bytes to add.</param>
        public static uint Append(uint crc, ReadOnlySpan<byte> data)
        {
            uint[] table = Table;
            uint c = ~crc;
            foreach (byte b in data)
            {
                c = table[(c ^ b) & 0xFF] ^ (c >> 8);
            }

            return ~c;
        }

        private static uint[] BuildTable()
        {
            var table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int k = 0; k < 8; k++)
                {
                    c = (c & 1) != 0 ? Polynomial ^ (c >> 1) : c >> 1;
                }

                table[i] = c;
            }

            return table;
        }
    }
}
