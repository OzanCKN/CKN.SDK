namespace CKN.Sdk.Game.Replay
{
    /// <summary>
    /// Constants of the replay container, format version 1.
    /// </summary>
    /// <remarks>
    /// <code>
    /// file    = "CKNR" | u16 containerVersion (1) | u8 compression (0 none, 1 Deflate) | body
    /// body    = record*                  (Deflate-compressed when compression = 1)
    /// record  = u8 type | varuint length | payload
    /// order   = Header, { Bundle | Checkpoint | Keyframe }, Footer, [ Signature ]
    /// digest  = SHA-256( "CKNR-DIGEST-1" | every record byte from Header through Footer )
    /// </code>
    /// The digest covers the uncompressed records, so it does not depend on the Deflate implementation that wrote the
    /// file. The optional signature record (ECDSA P-256, r ‖ s) signs the digest and is not covered by it.
    /// </remarks>
    public static class ReplayFormat
    {
        /// <summary>Container version written and accepted by this library.</summary>
        public const ushort ContainerVersion = 1;

        /// <summary>Header payload version.</summary>
        public const int HeaderVersion = 1;

        /// <summary>Compression byte: records stored as is.</summary>
        public const byte CompressionNone = 0;

        /// <summary>Compression byte: records stored as one raw Deflate stream (RFC 1951).</summary>
        public const byte CompressionDeflate = 1;

        /// <summary>Record type: header (first record, exactly once).</summary>
        public const byte RecordHeader = 1;

        /// <summary>Record type: one turn bundle in canonical lockstep encoding.</summary>
        public const byte RecordBundle = 2;

        /// <summary>Record type: a state checksum.</summary>
        public const byte RecordCheckpoint = 3;

        /// <summary>Record type: a full snapshot for seeking.</summary>
        public const byte RecordKeyframe = 4;

        /// <summary>Record type: footer (exactly once, after the last bundle).</summary>
        public const byte RecordFooter = 5;

        /// <summary>Record type: signature over the digest (optional, last).</summary>
        public const byte RecordSignature = 6;

        /// <summary>Length of the file preamble (magic, version, compression).</summary>
        public const int PreambleLength = 7;

        /// <summary>Longest game identifier or build string in bytes (printable ASCII).</summary>
        public const int MaxIdentifierLength = 64;

        /// <summary>Length of the simulation and rules hashes (SHA-256).</summary>
        public const int ContentHashLength = 32;

        internal static readonly byte[] Magic = { (byte)'C', (byte)'K', (byte)'N', (byte)'R' };

        internal static readonly byte[] DigestDomain =
        {
            (byte)'C', (byte)'K', (byte)'N', (byte)'R', (byte)'-', (byte)'D', (byte)'I', (byte)'G', (byte)'E', (byte)'S', (byte)'T', (byte)'-', (byte)'1',
        };
    }
}
