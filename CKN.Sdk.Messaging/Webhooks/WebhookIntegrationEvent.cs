using CKN.Sdk.Core.Events;

namespace CKN.Sdk.Messaging.Webhooks;

/// <summary>
/// An integration event that carries a verified external webhook payload.
/// </summary>
public record WebhookIntegrationEvent : IntegrationEvent
{
    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="payload">The raw, verified request body.</param>
    /// <param name="providerEventName">The provider's event name.</param>
    public WebhookIntegrationEvent(string payload, string providerEventName)
    {
        Payload = payload;
        ProviderEventName = providerEventName;
    }

    /// <summary>Gets the raw, verified request body.</summary>
    public string Payload { get; }

    /// <summary>Gets the provider's event name.</summary>
    public string ProviderEventName { get; }
}
