using System;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// The CKN webhook signature scheme: <c>HMAC-SHA256(secret, "{unix-seconds}." + raw body)</c>, sent as
/// <c>X-Ckn-Signature: sha256=&lt;lowercase hex&gt;</c> together with <c>X-Ckn-Timestamp: &lt;unix-seconds&gt;</c>.
/// </summary>
/// <remarks>
/// Signing the timestamp together with the body lets the receiver reject old requests (timestamp tolerance) and
/// remember each accepted signature for the length of that window (replay protection). Senders must sign every
/// delivery again, including retries, with the current time.
/// </remarks>
public static class WebhookSignature
{
    /// <summary>The default header that carries the signature.</summary>
    public const string SignatureHeaderName = "X-Ckn-Signature";

    /// <summary>The default header that carries the Unix timestamp in seconds.</summary>
    public const string TimestampHeaderName = "X-Ckn-Timestamp";

    /// <summary>The prefix of the signature header value.</summary>
    public const string SchemePrefix = "sha256=";

    /// <summary>The largest accepted timestamp: 9999-12-31T23:59:59Z, the last second <see cref="DateTimeOffset"/> can hold.</summary>
    public const long MaximumUnixTimeSeconds = 253_402_300_799;

    /// <summary>The size of an HMAC-SHA256 value in bytes.</summary>
    internal const int HashSizeBytes = 32;

    /// <summary>
    /// Computes the signature header value for a request. Senders use it to sign deliveries; tests use it to build requests.
    /// </summary>
    /// <param name="secret">The shared secret.</param>
    /// <param name="unixTimeSeconds">The delivery time in Unix seconds; it must also be sent in the timestamp header.</param>
    /// <param name="body">The exact request body bytes.</param>
    /// <returns>The header value, for example <c>sha256=5f1c…</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="secret"/> is null or empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="unixTimeSeconds"/> is negative or after year 9999.</exception>
    public static string Compute(string secret, long unixTimeSeconds, ReadOnlySpan<byte> body)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        if (unixTimeSeconds < 0 || unixTimeSeconds > MaximumUnixTimeSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(unixTimeSeconds), unixTimeSeconds, "The timestamp must be between 0 and year 9999.");
        }

        Span<byte> hash = stackalloc byte[HashSizeBytes];
        ComputeHash(Encoding.UTF8.GetBytes(secret), unixTimeSeconds, body, hash);
        return SchemePrefix + Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>
    /// Writes <c>HMAC-SHA256(key, "{unixTimeSeconds}." + body)</c> into <paramref name="destination"/> without copying the body.
    /// </summary>
    internal static void ComputeHash(byte[] key, long unixTimeSeconds, ReadOnlySpan<byte> body, Span<byte> destination)
    {
        // A long has at most 19 digits; one more byte holds the '.' separator.
        Span<byte> prefix = stackalloc byte[20];
        Utf8Formatter.TryFormat(unixTimeSeconds, prefix, out var digits);
        prefix[digits] = (byte)'.';

        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, key);
        hmac.AppendData(prefix[..(digits + 1)]);
        hmac.AppendData(body);
        hmac.GetHashAndReset(destination);
    }
}
