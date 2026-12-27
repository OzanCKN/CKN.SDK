using System.Threading;
using System.Threading.Tasks;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// Verifies signed webhooks received outside <c>MapCknWebhook</c> (for example in a controller) and bridges them to the event bus.
/// </summary>
public interface IWebhookReceiver
{
    /// <summary>
    /// Verifies the request (signature, timestamp tolerance, replay protection) and, when it is valid, publishes it as
    /// a <see cref="WebhookIntegrationEvent"/>.
    /// </summary>
    /// <param name="payload">The raw request body, unchanged; the signature covers its exact UTF-8 bytes.</param>
    /// <param name="signature">The signature header value (<see cref="WebhookSignatureOptions.SignatureHeaderName"/>).</param>
    /// <param name="timestamp">The timestamp header value (<see cref="WebhookSignatureOptions.TimestampHeaderName"/>).</param>
    /// <param name="optionsName">The sender name registered with <see cref="WebhookServiceCollectionExtensions"/>. The secret stays in configuration.</param>
    /// <param name="eventName">The provider event name stored in the published event.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns><see langword="true"/> when the request was valid and published; otherwise <see langword="false"/>.</returns>
    Task<bool> ReceiveAsync(string payload, string? signature, string? timestamp, string optionsName, string eventName, CancellationToken cancellationToken = default);
}
