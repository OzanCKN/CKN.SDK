using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CKN.Sdk.Core.Events;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// The default <see cref="IWebhookReceiver"/>: verifies with <see cref="WebhookSignatureVerifier"/> and publishes to <see cref="IEventBus"/>.
/// </summary>
public class WebhookReceiver : IWebhookReceiver
{
    private readonly IEventBus _eventBus;
    private readonly WebhookSignatureVerifier _verifier;
    private readonly IOptionsMonitor<WebhookSignatureOptions> _options;
    private readonly ILogger<WebhookReceiver> _logger;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="eventBus">The event bus that receives verified webhooks.</param>
    /// <param name="verifier">The signature verifier.</param>
    /// <param name="options">The per-sender settings.</param>
    /// <param name="logger">The logger.</param>
    public WebhookReceiver(
        IEventBus eventBus,
        WebhookSignatureVerifier verifier,
        IOptionsMonitor<WebhookSignatureOptions> options,
        ILogger<WebhookReceiver> logger)
    {
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        _verifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public async Task<bool> ReceiveAsync(
        string payload,
        string? signature,
        string? timestamp,
        string optionsName,
        string eventName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(optionsName);
        ArgumentException.ThrowIfNullOrEmpty(eventName);

        var options = _options.Get(optionsName);
        var body = Encoding.UTF8.GetBytes(payload);
        if (body.Length > options.MaxBodyBytes)
        {
            _logger.LogWarning("Webhook {EventName} rejected: the body is larger than {Limit} bytes.", eventName, options.MaxBodyBytes);
            return false;
        }

        var result = await _verifier.VerifyAsync(body, signature, timestamp, options, cancellationToken).ConfigureAwait(false);
        if (result != WebhookVerificationResult.Valid)
        {
            _logger.LogWarning("Webhook {EventName} rejected: {Reason}.", eventName, result);
            return false;
        }

        try
        {
            await _eventBus.PublishAsync(new WebhookIntegrationEvent(payload, eventName), cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Webhook bridged to the event bus as {EventName}.", eventName);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Failed to publish webhook {EventName} to the event bus.", eventName);
            return false;
        }
    }
}
