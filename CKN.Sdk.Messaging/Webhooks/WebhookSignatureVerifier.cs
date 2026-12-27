using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// Verifies signed webhook requests: signature, timestamp tolerance and replay protection (see <see cref="WebhookSignature"/>).
/// </summary>
/// <remarks>
/// The checks run from cheapest to most expensive, and the replay cache is touched only after the signature has been
/// proven, so unauthenticated traffic cannot grow it. Signatures are compared in constant time.
/// </remarks>
public sealed class WebhookSignatureVerifier
{
    private readonly IWebhookReplayCache _replayCache;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="replayCache">The cache that remembers accepted signatures.</param>
    /// <param name="timeProvider">The server clock.</param>
    public WebhookSignatureVerifier(IWebhookReplayCache replayCache, TimeProvider timeProvider)
    {
        _replayCache = replayCache ?? throw new ArgumentNullException(nameof(replayCache));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <summary>
    /// Verifies one request and, when it is valid, records it in the replay cache.
    /// </summary>
    /// <param name="body">The exact request body bytes.</param>
    /// <param name="signatureHeader">The value of the signature header, or <see langword="null"/> when it is missing.</param>
    /// <param name="timestampHeader">The value of the timestamp header, or <see langword="null"/> when it is missing.</param>
    /// <param name="options">The sender's settings; they must be valid (see <see cref="WebhookSignatureOptions.GetValidationErrors"/>).</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The verification outcome. Only <see cref="WebhookVerificationResult.Valid"/> may be processed.</returns>
    /// <exception cref="InvalidOperationException"><paramref name="options"/> are not valid.</exception>
    public async ValueTask<WebhookVerificationResult> VerifyAsync(
        ReadOnlyMemory<byte> body,
        string? signatureHeader,
        string? timestampHeader,
        WebhookSignatureOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var errors = options.GetValidationErrors();
        if (errors.Count > 0)
        {
            throw new InvalidOperationException("Webhook signature options are invalid: " + string.Join(" ", errors));
        }

        var result = CheckSignature(body.Span, signatureHeader, timestampHeader, options, out var timestamp, out var replayKey);
        if (result != WebhookVerificationResult.Valid)
        {
            return result;
        }

        // The clock is compared in whole seconds, so the request stays acceptable for the whole tolerance second. The
        // entry must outlive that second, or the same request could be replayed during it.
        var expiresAt = DateTimeOffset.FromUnixTimeSeconds(timestamp) + options.TimestampTolerance + TimeSpan.FromSeconds(1);
        var isNew = await _replayCache.TryRegisterAsync(replayKey, expiresAt, cancellationToken).ConfigureAwait(false);
        return isNew ? WebhookVerificationResult.Valid : WebhookVerificationResult.Replayed;
    }

    private WebhookVerificationResult CheckSignature(
        ReadOnlySpan<byte> body,
        string? signatureHeader,
        string? timestampHeader,
        WebhookSignatureOptions options,
        out long timestamp,
        out string replayKey)
    {
        timestamp = 0;
        replayKey = string.Empty;

        if (string.IsNullOrEmpty(signatureHeader) || string.IsNullOrEmpty(timestampHeader))
        {
            return WebhookVerificationResult.MissingHeaders;
        }

        if (!TryParseTimestamp(timestampHeader, out timestamp))
        {
            return WebhookVerificationResult.MalformedTimestamp;
        }

        // Both values are within [0, year 9999] in seconds, so the subtraction cannot overflow.
        var skewSeconds = Math.Abs(_timeProvider.GetUtcNow().ToUnixTimeSeconds() - timestamp);
        if (skewSeconds > (long)options.TimestampTolerance.TotalSeconds)
        {
            return WebhookVerificationResult.TimestampOutsideTolerance;
        }

        Span<byte> provided = stackalloc byte[WebhookSignature.HashSizeBytes];
        if (!TryParseSignature(signatureHeader, provided))
        {
            return WebhookVerificationResult.MalformedSignature;
        }

        Span<byte> expected = stackalloc byte[WebhookSignature.HashSizeBytes];
        WebhookSignature.ComputeHash(Encoding.UTF8.GetBytes(options.Secret), timestamp, body, expected);
        var matches = CryptographicOperations.FixedTimeEquals(expected, provided);

        if (!matches && !string.IsNullOrWhiteSpace(options.PreviousSecret))
        {
            WebhookSignature.ComputeHash(Encoding.UTF8.GetBytes(options.PreviousSecret), timestamp, body, expected);
            matches = CryptographicOperations.FixedTimeEquals(expected, provided);
        }

        if (!matches)
        {
            return WebhookVerificationResult.InvalidSignature;
        }

        replayKey = Convert.ToHexString(provided);
        return WebhookVerificationResult.Valid;
    }

    private static bool TryParseTimestamp(string value, out long timestamp)
    {
        // NumberStyles.None accepts digits only: no sign, no white space, no separators, no exponent.
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out timestamp)
            && timestamp <= WebhookSignature.MaximumUnixTimeSeconds;
    }

    private static bool TryParseSignature(string value, Span<byte> destination)
    {
        var hex = value.AsSpan().Trim();
        if (hex.StartsWith(WebhookSignature.SchemePrefix, StringComparison.OrdinalIgnoreCase))
        {
            hex = hex[WebhookSignature.SchemePrefix.Length..];
        }

        if (hex.Length != destination.Length * 2)
        {
            return false;
        }

        for (var i = 0; i < destination.Length; i++)
        {
            var high = HexValue(hex[2 * i]);
            var low = HexValue(hex[(2 * i) + 1]);
            if ((high | low) < 0)
            {
                return false;
            }

            destination[i] = (byte)((high << 4) | low);
        }

        return true;
    }

    private static int HexValue(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        >= 'A' and <= 'F' => c - 'A' + 10,
        _ => -1
    };
}
