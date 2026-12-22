using System.Text;
using CKN.Sdk.Core.Events;
using CKN.Sdk.Messaging.Webhooks;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using static CKN.Sdk.Tests.Messaging.WebhookTestSupport;

namespace CKN.Sdk.Tests.Messaging;

/// <summary>SEC-10 / S03-T05: the mapped webhook endpoint must reject unsigned, invalid, expired and replayed calls.</summary>
public class WebhookEndpointTests
{
    private const string Sender = "partner";
    private static readonly byte[] Body = Encoding.UTF8.GetBytes("{\"OrderId\":\"A-1\"}");

    private readonly Mock<IEventBus> _eventBus = new();
    private readonly ManualTimeProvider _time = new(Now);

    [Fact]
    public async Task ValidRequest_PublishesEvent()
    {
        var (handler, services) = CreateEndpoint();

        var context = CreateRequest(services, Body, Sign(Secret, Now, Body), Timestamp(Now));
        await handler(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        _eventBus.Verify(b => b.PublishAsync(It.Is<PartnerPaymentEvent>(e => e.OrderId == "A-1"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnsignedRequest_IsRejectedWithGenericError()
    {
        var (handler, services) = CreateEndpoint();

        var context = CreateRequest(services, Body, signature: null, timestamp: null);
        await handler(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        var responseBody = await ReadResponseAsync(context);
        responseBody.Should().Contain("Webhook rejected.");
        responseBody.Should().NotContain(nameof(WebhookVerificationResult.MissingHeaders));
        VerifyNothingPublished();
    }

    [Fact]
    public async Task InvalidSignature_IsRejectedWithSameGenericError()
    {
        var (handler, services) = CreateEndpoint();

        var context = CreateRequest(services, Body, Sign(new string('x', 40), Now, Body), Timestamp(Now));
        await handler(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        (await ReadResponseAsync(context)).Should().NotContain(nameof(WebhookVerificationResult.InvalidSignature));
        VerifyNothingPublished();
    }

    [Fact]
    public async Task ExpiredRequest_IsRejected()
    {
        var (handler, services) = CreateEndpoint();
        var signedAt = Now.AddMinutes(-6);

        var context = CreateRequest(services, Body, Sign(Secret, signedAt, Body), Timestamp(signedAt));
        await handler(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        VerifyNothingPublished();
    }

    [Fact]
    public async Task ReplayedRequest_IsRejected()
    {
        var (handler, services) = CreateEndpoint();
        var signature = Sign(Secret, Now, Body);

        await handler(CreateRequest(services, Body, signature, Timestamp(Now)));
        var replay = CreateRequest(services, Body, signature, Timestamp(Now));
        await handler(replay);

        replay.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        _eventBus.Verify(b => b.PublishAsync(It.IsAny<PartnerPaymentEvent>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OversizedBody_IsRejectedBeforeVerification()
    {
        var (handler, services) = CreateEndpoint(o => o.MaxBodyBytes = 8);

        var context = CreateRequest(services, Body, Sign(Secret, Now, Body), Timestamp(Now));
        await handler(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        VerifyNothingPublished();
    }

    [Fact]
    public async Task SignedButInvalidJson_ReturnsBadRequest()
    {
        var (handler, services) = CreateEndpoint();
        var body = Encoding.UTF8.GetBytes("not json");

        var context = CreateRequest(services, body, Sign(Secret, Now, body), Timestamp(Now));
        await handler(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        VerifyNothingPublished();
    }

    [Fact]
    public void Mapping_WithoutSecret_FailsFast()
    {
        var act = () => CreateEndpoint(o => o.Secret = string.Empty);

        act.Should().Throw<InvalidOperationException>().WithMessage("*Secret*");
    }

    [Fact]
    public void Mapping_WithoutRegistration_FailsFast()
    {
        var services = new ServiceCollection().AddLogging().AddRouting().BuildServiceProvider();
        var routes = new TestEndpointRouteBuilder(services);

        var act = () => routes.MapCknWebhook<PartnerPaymentEvent>("/hooks/partner", Sender);

        act.Should().Throw<InvalidOperationException>().WithMessage("*AddCknWebhookSignatures*");
    }

    private (RequestDelegate Handler, IServiceProvider Services) CreateEndpoint(Action<WebhookSignatureOptions>? configure = null)
    {
        _eventBus
            .Setup(b => b.PublishAsync(It.IsAny<PartnerPaymentEvent>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddRouting();
        services.AddSingleton<TimeProvider>(_time);
        services.AddSingleton(_eventBus.Object);
        services.AddCknWebhookSignatures(Sender, options =>
        {
            options.Secret = Secret;
            configure?.Invoke(options);
        });

        var provider = services.BuildServiceProvider();
        var routes = new TestEndpointRouteBuilder(provider);
        routes.MapCknWebhook<PartnerPaymentEvent>("/hooks/partner", Sender);

        var endpoint = routes.DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().Single();
        return (endpoint.RequestDelegate!, provider);
    }

    private static DefaultHttpContext CreateRequest(IServiceProvider services, byte[] body, string? signature, string? timestamp)
    {
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = HttpMethods.Post;
        context.Request.Path = "/hooks/partner";
        context.Request.Body = new MemoryStream(body);
        context.Request.ContentLength = body.Length;
        context.Response.Body = new MemoryStream();

        if (signature is not null)
        {
            context.Request.Headers[WebhookSignature.SignatureHeaderName] = signature;
        }

        if (timestamp is not null)
        {
            context.Request.Headers[WebhookSignature.TimestampHeaderName] = timestamp;
        }

        return context;
    }

    private static async Task<string> ReadResponseAsync(HttpContext context)
    {
        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(context.Response.Body);
        return await reader.ReadToEndAsync();
    }

    private void VerifyNothingPublished() =>
        _eventBus.Verify(b => b.PublishAsync(It.IsAny<PartnerPaymentEvent>(), It.IsAny<CancellationToken>()), Times.Never);
}
