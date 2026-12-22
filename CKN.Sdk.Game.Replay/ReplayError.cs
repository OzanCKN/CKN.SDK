namespace CKN.Sdk.Game.Replay
{
    /// <summary>Why a replay could not be read. Values are stable (logged by tools and the backend).</summary>
    public enum ReplayError
    {
        /// <summary>No error.</summary>
        None = 0,

        /// <summary>The file ended inside a record or before the footer.</summary>
        Truncated = 1,

        /// <summary>The file, the decompressed stream or a record exceeds its limit.</summary>
        TooLarge = 2,

        /// <summary>The file does not start with the replay magic bytes.</summary>
        BadMagic = 3,

        /// <summary>The container version is unknown.</summary>
        UnsupportedVersion = 4,

        /// <summary>The compression method is unknown.</summary>
        UnsupportedCompression = 5,

        /// <summary>The compressed stream is corrupt.</summary>
        CorruptCompression = 6,

        /// <summary>A record type is unknown.</summary>
        UnknownRecord = 7,

        /// <summary>A record appears where the format does not allow it (for example a bundle after the footer).</summary>
        UnexpectedRecord = 8,

        /// <summary>A field is malformed (non-canonical integer, invalid text, out-of-range value).</summary>
        Malformed = 9,

        /// <summary>A record contains bytes after its last field.</summary>
        TrailingBytes = 10,

        /// <summary>Turn bundles are not consecutive.</summary>
        TurnNotSequential = 11,

        /// <summary>A checkpoint or keyframe refers to a turn that was not executed yet or goes backwards.</summary>
        OutOfOrder = 12,

        /// <summary>A turn bundle failed validation; see <see cref="ReplayReader.LastBundleError"/>.</summary>
        InvalidBundle = 13,

        /// <summary>The footer disagrees with the body (turn count).</summary>
        FooterMismatch = 14,

        /// <summary>More turns than <see cref="ReplayLimits.MaxTurns"/>.</summary>
        TooManyTurns = 15,
    }
}
