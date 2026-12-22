namespace CKN.Sdk.Game.Lockstep
{
    /// <summary>
    /// Why a batch, bundle or checksum was rejected. Values are stable because hosts log and count them as integrity signals:
    /// everything except <see cref="StaleTurn"/>, <see cref="TurnFull"/> and <see cref="PlayerNotConnected"/> means the
    /// sender produced data an honest client never produces.
    /// </summary>
    public enum LockstepError
    {
        /// <summary>No error.</summary>
        None = 0,

        /// <summary>The data ended early or a length field points past the end.</summary>
        Truncated = 1,

        /// <summary>Bytes remain after a complete message (canonical form violated).</summary>
        TrailingBytes = 2,

        /// <summary>The message is larger than the configured limit.</summary>
        TooLarge = 3,

        /// <summary>The wire format version is unknown.</summary>
        UnsupportedVersion = 4,

        /// <summary>The player slot is outside the configured range.</summary>
        InvalidSlot = 5,

        /// <summary>A command payload exceeds the configured limit.</summary>
        PayloadTooLarge = 6,

        /// <summary>A player placed more commands in one message or turn than allowed.</summary>
        TooManyCommands = 7,

        /// <summary>The message targets a turn too far ahead of the open turn.</summary>
        TurnOutOfWindow = 8,

        /// <summary>A sequence number was reused or went backwards (replayed or reordered command).</summary>
        SequenceNotIncreasing = 9,

        /// <summary>Commands in a bundle are not in canonical (slot, sequence) order.</summary>
        NotCanonicalOrder = 10,

        /// <summary>The turn number is negative, not on a checksum boundary or otherwise invalid.</summary>
        InvalidTurn = 11,

        /// <summary>The announced input delay is outside 1 … MaxTurnWindow.</summary>
        InvalidInputDelay = 12,

        /// <summary>The player exceeded the upstream byte budget.</summary>
        RateLimited = 13,

        /// <summary>The turn was already executed or evaluated; harmless retransmission.</summary>
        StaleTurn = 14,

        /// <summary>A second, different message arrived for a turn or checkpoint that already has one.</summary>
        DuplicateConflict = 15,

        /// <summary>No turn inside the window had room for the batch; the client should resend later.</summary>
        TurnFull = 16,

        /// <summary>The player slot is not connected.</summary>
        PlayerNotConnected = 17,

        /// <summary>A field is not in canonical form (non-minimal variable-length integer, value out of range).</summary>
        Malformed = 18,
    }
}
