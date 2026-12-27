using System;
using System.Collections.Generic;
using System.Text;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// Settings for verifying signed webhook requests from one sender (see <see cref="WebhookSignature"/>).
/// </summary>
/// <remarks>
/// Register one named instance per sender with
/// <see cref="WebhookServiceCollectionExtensions.AddCknWebhookSignatures(Microsoft.Extensions.DependencyInjection.IServiceCollection, string, Microsoft.Extensions.Configuration.IConfiguration)"/>.
/// The secret must come from a secret store or an environment variable. There is no built-in secret: a missing or
/// short secret stops the application at startup instead of accepting unsigned calls.
/// </remarks>
public sealed class WebhookSignatureOptions
{
    /// <summary>The minimum secret length in bytes (256 bits, the HMAC-SHA256 output size).</summary>
    public const int MinimumSecretBytes = 32;

    /// <summary>The largest accepted body limit (16 MiB).</summary>
    public const int MaximumBodyLimitBytes = 16 * 1024 * 1024;

    /// <summary>The largest allowed timestamp tolerance. Longer windows only make the replay cache larger.</summary>
    public static readonly TimeSpan MaximumTimestampTolerance = TimeSpan.FromMinutes(15);

    /// <summary>Gets or sets the shared secret that signs requests. Required; at least <see cref="MinimumSecretBytes"/> bytes in UTF-8.</summary>
    public string Secret { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the previous secret. It is accepted next to <see cref="Secret"/> only while a rotation is in
    /// progress; remove it once every sender uses the new secret.
    /// </summary>
    public string? PreviousSecret { get; set; }

    /// <summary>Gets or sets how far the request timestamp may differ from the server clock, in both directions. Default: 5 minutes.</summary>
    public TimeSpan TimestampTolerance { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Gets or sets the largest accepted request body in bytes. Default: 256 KiB.</summary>
    public int MaxBodyBytes { get; set; } = 256 * 1024;

    /// <summary>Gets or sets the header that carries the signature. Default: <see cref="WebhookSignature.SignatureHeaderName"/>.</summary>
    public string SignatureHeaderName { get; set; } = WebhookSignature.SignatureHeaderName;

    /// <summary>Gets or sets the header that carries the timestamp. Default: <see cref="WebhookSignature.TimestampHeaderName"/>.</summary>
    public string TimestampHeaderName { get; set; } = WebhookSignature.TimestampHeaderName;

    /// <summary>
    /// Returns the configuration problems of this instance. An empty list means the options can be used.
    /// </summary>
    /// <returns>Human-readable problems; secret values are never included.</returns>
    public IReadOnlyList<string> GetValidationErrors()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(Secret))
        {
            errors.Add("Secret is not configured. Provide it through a secret store or an environment variable; no built-in secret exists.");
        }
        else if (Encoding.UTF8.GetByteCount(Secret) < MinimumSecretBytes)
        {
            errors.Add($"Secret must be at least {MinimumSecretBytes} bytes long.");
        }

        if (!string.IsNullOrWhiteSpace(PreviousSecret) && Encoding.UTF8.GetByteCount(PreviousSecret) < MinimumSecretBytes)
        {
            errors.Add($"PreviousSecret must be at least {MinimumSecretBytes} bytes long when it is set.");
        }

        if (TimestampTolerance <= TimeSpan.Zero || TimestampTolerance > MaximumTimestampTolerance)
        {
            errors.Add($"TimestampTolerance must be greater than zero and at most {MaximumTimestampTolerance.TotalMinutes} minutes.");
        }

        if (MaxBodyBytes <= 0 || MaxBodyBytes > MaximumBodyLimitBytes)
        {
            errors.Add($"MaxBodyBytes must be between 1 and {MaximumBodyLimitBytes}.");
        }

        if (string.IsNullOrWhiteSpace(SignatureHeaderName) || string.IsNullOrWhiteSpace(TimestampHeaderName))
        {
            errors.Add("SignatureHeaderName and TimestampHeaderName must be set.");
        }

        return errors;
    }
}
