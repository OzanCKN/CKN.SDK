using System.Text;
using CKN.Sdk.Core.Events;
using CKN.Sdk.Messaging.Webhooks;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using static CKN.Sdk.Tests.Messaging.WebhookTestSupport;

namespace CKN.Sdk.Tests.Messaging;

public class WebhookReceiverTests
{
    private const string Sender = "partner";
    private const string Payload = "{\"data\":\"test\"}";
    private const string EventName = "test.webhook";
    private static readonly byte[] PayloadBytes = Encoding.UTF8.GetBytes(Payload);

    private readonly Mock<IEventBus> _eventBus = new();
    private readonly ManualTimeProvider _time = new(Now);
    private readonly IWebhookReceiver _receiver;

    public WebhookReceiverTests()
    {
        _eventBus
            .Setup(b => b.PublishAsync(It.IsAny<WebhookIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_time);
        services.AddSingleton(_eventBus.Object);
        services.AddCknWebhookSignatures(Sender, options =>
        {
            options.Secret = Secret;
            options.MaxBodyBytes = 1024;
        });

        _receiver = services.BuildServiceProvider().GetRequiredService<IWebhookReceiver>();
    }

    [Fact]
    public async Task ReceiveAsync_WithValidSignature_PublishesEventAndReturnsTrue()
    {
        var result = await _receiver.ReceiveAsync(Payload, Sign(Secret, Now, PayloadBytes), Timestamp(Now), Sender, EventName);

        result.Should().BeTrue();
        _eventBus.Verify(
            b => b.PublishAsync(It.Is<WebhookIntegrationEvent>(e => e.Payload == Payload && e.ProviderEventName == EventName), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ReceiveAsync_WithInvalidSignature_ReturnsFalseAndDoesNotPublish()
    {
        var result = await _receiver.ReceiveAsync(Payload, "invalid-signature-here", Timestamp(Now), Sender, EventName);

        result.Should().BeFalse();
        VerifyNothingPublished();
    }

    [Fact]
    public async Task ReceiveAsync_WithoutTimestamp_ReturnsFalse()
    {
        var result = await _receiver.ReceiveAsync(Payload, Sign(Secret, Now, PayloadBytes), timestamp: null, Sender, EventName);

        result.Should().BeFalse();
        VerifyNothingPublished();
    }

    [Fact]
    public async Task ReceiveAsync_WithExpiredRequest_ReturnsFalse()
    {
        var signedAt = Now.AddMinutes(-10);

        var result = await _receiver.ReceiveAsync(Payload, Sign(Secret, signedAt, PayloadBytes), Timestamp(signedAt), Sender, EventName);

        result.Should().BeFalse();
        VerifyNothingPublished();
    }

    [Fact]
    public async Task ReceiveAsync_WithReplayedRequest_ReturnsFalseTheSecondTime()
    {
        var signature = Sign(Secret, Now, PayloadBytes);

        var first = await _receiver.ReceiveAsync(Payload, signature, Timestamp(Now), Sender, EventName);
        var replay = await _receiver.ReceiveAsync(Payload, signature, Timestamp(Now), Sender, EventName);

        first.Should().BeTrue();
        replay.Should().BeFalse();
    }

    [Fact]
    public async Task ReceiveAsync_WithOversizedPayload_ReturnsFalse()
    {
        var payload = new string('a', 2048);
        var bytes = Encoding.UTF8.GetBytes(payload);

        var result = await _receiver.ReceiveAsync(payload, Sign(Secret, Now, bytes), Timestamp(Now), Sender, EventName);

        result.Should().BeFalse();
        VerifyNothingPublished();
    }

    [Fact]
    public async Task ReceiveAsync_WhenPublishFails_ReturnsFalse()
    {
        _eventBus
            .Setup(b => b.PublishAsync(It.IsAny<WebhookIntegrationEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("broker down"));

        var result = await _receiver.ReceiveAsync(Payload, Sign(Secret, Now, PayloadBytes), Timestamp(Now), Sender, EventName);

        result.Should().BeFalse();
    }

    private void VerifyNothingPublished() =>
        _eventBus.Verify(b => b.PublishAsync(It.IsAny<WebhookIntegrationEvent>(), It.IsAny<CancellationToken>()), Times.Never);
}
