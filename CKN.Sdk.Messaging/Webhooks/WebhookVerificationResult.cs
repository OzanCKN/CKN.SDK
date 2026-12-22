namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// The outcome of verifying a signed webhook request. Only <see cref="Valid"/> may be processed.
/// </summary>
/// <remarks>
/// The reason is for server logs only. Clients always receive the same generic rejection, so an attacker cannot
/// learn which check failed.
/// </remarks>
public enum WebhookVerificationResult
{
    /// <summary>The signature matches, the timestamp is inside the tolerance and the request was not seen before.</summary>
    Valid = 0,

    /// <summary>The signature or timestamp header is missing.</summary>
    MissingHeaders = 1,

    /// <summary>The timestamp header is not a plain non-negative number of Unix seconds.</summary>
    MalformedTimestamp = 2,

    /// <summary>The timestamp is older or newer than the configured tolerance allows.</summary>
    TimestampOutsideTolerance = 3,

    /// <summary>The signature header is not <c>sha256=</c> followed by 64 hexadecimal characters.</summary>
    MalformedSignature = 4,

    /// <summary>The signature does not match the body and timestamp for any configured secret.</summary>
    InvalidSignature = 5,

    /// <summary>The same signed request was already accepted inside the tolerance window, or the replay cache is full.</summary>
    Replayed = 6
}
