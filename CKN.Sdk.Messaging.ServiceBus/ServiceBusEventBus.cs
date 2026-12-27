using System;
using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using CKN.Sdk.Core.Events;
using Microsoft.Extensions.Options;

namespace CKN.Sdk.Messaging.ServiceBus;

/// <summary>
/// Publishes integration events to Azure Service Bus.
/// </summary>
/// <remarks>
/// <para>
/// Each event is sent as JSON to <see cref="ServiceBusOptions.EntityName"/> or, when that is not set, to the queue or
/// topic named after the event type. The entity must already exist. <c>Subject</c> carries the event type name, so
/// topic subscriptions can filter on it, and <c>MessageId</c> carries <see cref="IIntegrationEvent.EventId"/>, so an
/// entity with duplicate detection drops repeated sends.
/// </para>
/// <para>
/// Receiving is not implemented: <see cref="Subscribe{TEvent,THandler}"/> and <see cref="Unsubscribe{TEvent,THandler}"/>
/// throw instead of accepting a handler that would never run.
/// </para>
/// </remarks>
public class ServiceBusEventBus : IEventBus
{
    private const string ReceivingNotSupported =
        "CKN.Sdk.Messaging.ServiceBus only publishes events. Receive them with a ServiceBusProcessor created from the registered ServiceBusClient.";

    // Senders are thread-safe, share the client's connection and are closed together with it.
    private readonly ConcurrentDictionary<string, Lazy<ServiceBusSender>> _senders = new(StringComparer.OrdinalIgnoreCase);
    private readonly ServiceBusClient _client;
    private readonly string? _entityName;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceBusEventBus"/> class.
    /// </summary>
    /// <param name="client">The Service Bus client. Its owner disposes it.</param>
    /// <param name="options">The provider options.</param>
    public ServiceBusEventBus(ServiceBusClient client, IOptions<ServiceBusOptions> options)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(options);

        _client = client;
        _entityName = string.IsNullOrWhiteSpace(options.Value.EntityName) ? null : options.Value.EntityName;
    }

    /// <inheritdoc/>
    public Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(@event);

        // The runtime type, so that an event published through a base type keeps all its data.
        var eventType = @event.GetType();
        var message = new ServiceBusMessage(JsonSerializer.SerializeToUtf8Bytes(@event, eventType))
        {
            MessageId = @event.EventId.ToString(),
            Subject = eventType.Name,
            ContentType = "application/json"
        };

        var sender = _senders.GetOrAdd(
            _entityName ?? eventType.Name,
            static (name, client) => new Lazy<ServiceBusSender>(() => client.CreateSender(name)),
            _client);

        return sender.Value.SendMessageAsync(message, cancellationToken);
    }

    /// <summary>Not supported; see the remarks of <see cref="ServiceBusEventBus"/>.</summary>
    /// <typeparam name="TEvent">The type of the event.</typeparam>
    /// <typeparam name="THandler">The type of the event handler.</typeparam>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Subscribe<TEvent, THandler>()
        where TEvent : IIntegrationEvent
        where THandler : IEventHandler<TEvent> => throw new NotSupportedException(ReceivingNotSupported);

    /// <summary>Not supported; see the remarks of <see cref="ServiceBusEventBus"/>.</summary>
    /// <typeparam name="TEvent">The type of the event.</typeparam>
    /// <typeparam name="THandler">The type of the event handler.</typeparam>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Unsubscribe<TEvent, THandler>()
        where TEvent : IIntegrationEvent
        where THandler : IEventHandler<TEvent> => throw new NotSupportedException(ReceivingNotSupported);
}
