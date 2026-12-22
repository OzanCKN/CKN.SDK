namespace CKN.Sdk.Game.BuildCodes
{
    /// <summary>Why a build code was rejected. Values are stable so the UI can map them to localised messages.</summary>
    public enum BuildCodeError
    {
        /// <summary>No error.</summary>
        None = 0,

        /// <summary>The input is empty or only whitespace, or the payload is empty.</summary>
        Empty = 1,

        /// <summary>The input is longer than the configured maximum.</summary>
        TooLong = 2,

        /// <summary>The input does not start with the expected marker letters.</summary>
        InvalidPrefix = 3,

        /// <summary>The marker letters match but the format version is not supported.</summary>
        UnsupportedVersion = 4,

        /// <summary>The separators between marker, payload and check are missing or misplaced.</summary>
        InvalidStructure = 5,

        /// <summary>A character is outside the Crockford Base32 alphabet.</summary>
        InvalidCharacter = 6,

        /// <summary>The payload length cannot come from any whole number of bytes.</summary>
        InvalidLength = 7,

        /// <summary>The unused bits of the last payload character are not zero.</summary>
        NonCanonicalPadding = 8,

        /// <summary>The check characters do not match (typo or truncated copy).</summary>
        ChecksumMismatch = 9,

        /// <summary>The payload is larger than the configured maximum.</summary>
        PayloadTooLarge = 10,

        /// <summary>The caller's destination buffer is too small.</summary>
        DestinationTooSmall = 11,
    }
}
