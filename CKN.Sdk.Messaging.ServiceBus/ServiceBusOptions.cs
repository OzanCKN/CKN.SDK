namespace CKN.Sdk.Messaging.ServiceBus;

/// <summary>
/// Configuration options for Azure Service Bus provider.
/// </summary>
public class ServiceBusOptions
{
    /// <summary>
    /// Gets or sets the Azure Service Bus connection string.
    /// </summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the queue or topic that receives every event. When it is not set, each event goes to the queue or
    /// topic named after its type, for example <c>InvoiceApprovedEvent</c>.
    /// </summary>
    public string? EntityName { get; set; }
}
