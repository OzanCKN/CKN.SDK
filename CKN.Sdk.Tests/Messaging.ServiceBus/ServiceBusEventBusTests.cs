using System.Text.Json;
using Azure.Messaging.ServiceBus;
using CKN.Sdk.Core.Events;
using CKN.Sdk.Messaging.ServiceBus;
using FluentAssertions;
using Moq;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace CKN.Sdk.Tests.Messaging.ServiceBus;

public class ServiceBusEventBusTests
{
    private readonly Mock<ServiceBusClient> _client = new();
    private readonly Mock<ServiceBusSender> _sender = new();
    private readonly List<ServiceBusMessage> _sent = [];

    public ServiceBusEventBusTests()
    {
        _client.Setup(c => c.CreateSender(It.IsAny<string>())).Returns(_sender.Object);
        _sender
            .Setup(s => s.SendMessageAsync(It.IsAny<ServiceBusMessage>(), It.IsAny<CancellationToken>()))
            .Callback<ServiceBusMessage, CancellationToken>((message, _) => _sent.Add(message))
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task PublishAsync_SendsEventToEntityNamedAfterEventType()
    {
        var integrationEvent = new InvoiceApprovedEvent { InvoiceNo = "INV-100" };

        await CreateBus().PublishAsync(integrationEvent);

        _client.Verify(c => c.CreateSender(nameof(InvoiceApprovedEvent)), Times.Once);
        var message = _sent.Should().ContainSingle().Subject;
        message.MessageId.Should().Be(integrationEvent.EventId.ToString());
        message.Subject.Should().Be(nameof(InvoiceApprovedEvent));
        message.ContentType.Should().Be("application/json");
        JsonSerializer.Deserialize<InvoiceApprovedEvent>(message.Body.ToMemory().Span).Should().Be(integrationEvent);
    }

    [Fact]
    public async Task PublishAsync_ThroughInterfaceType_SerializesTheRuntimeType()
    {
        IIntegrationEvent integrationEvent = new InvoiceApprovedEvent { InvoiceNo = "INV-101" };

        await CreateBus().PublishAsync(integrationEvent);

        _sent.Should().ContainSingle().Which.Body.ToString().Should().Contain("INV-101");
    }

    [Fact]
    public async Task PublishAsync_WithEntityName_SendsEveryEventThere()
    {
        var bus = CreateBus(new ServiceBusOptions { EntityName = "ckn-events" });

        await bus.PublishAsync(new InvoiceApprovedEvent());
        await bus.PublishAsync(new InvoiceRejectedEvent());

        _client.Verify(c => c.CreateSender("ckn-events"), Times.Once, "senders are reused");
        _client.Verify(c => c.CreateSender(It.IsAny<string>()), Times.Once);
        _sent.Select(m => m.Subject).Should().Equal(nameof(InvoiceApprovedEvent), nameof(InvoiceRejectedEvent));
    }

    [Fact]
    public async Task PublishAsync_WhenSendFails_PropagatesTheError()
    {
        _sender
            .Setup(s => s.SendMessageAsync(It.IsAny<ServiceBusMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ServiceBusException("missing", ServiceBusFailureReason.MessagingEntityNotFound));

        var act = () => CreateBus().PublishAsync(new InvoiceApprovedEvent());

        await act.Should().ThrowAsync<ServiceBusException>();
    }

    [Fact]
    public void SubscribeAndUnsubscribe_FailInsteadOfSilentlyIgnoringTheHandler()
    {
        var bus = CreateBus();

        var subscribe = () => bus.Subscribe<InvoiceApprovedEvent, InvoiceApprovedHandler>();
        var unsubscribe = () => bus.Unsubscribe<InvoiceApprovedEvent, InvoiceApprovedHandler>();

        subscribe.Should().Throw<NotSupportedException>().WithMessage("*ServiceBusProcessor*");
        unsubscribe.Should().Throw<NotSupportedException>();
    }

    private ServiceBusEventBus CreateBus(ServiceBusOptions? options = null) =>
        new(_client.Object, MsOptions.Create(options ?? new ServiceBusOptions()));

    public sealed record InvoiceApprovedEvent : IntegrationEvent
    {
        public string InvoiceNo { get; init; } = string.Empty;
    }

    public sealed record InvoiceRejectedEvent : IntegrationEvent;

    private sealed class InvoiceApprovedHandler : IEventHandler<InvoiceApprovedEvent>
    {
        public Task HandleAsync(InvoiceApprovedEvent @event, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
