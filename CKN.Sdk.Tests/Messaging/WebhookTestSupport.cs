using System.Globalization;
using CKN.Sdk.Core.Events;
using CKN.Sdk.Messaging.Webhooks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace CKN.Sdk.Tests.Messaging;

/// <summary>Shared values and fakes for the webhook tests.</summary>
internal static class WebhookTestSupport
{
    /// <summary>A test-only secret; a repeated character keeps secret scanners quiet.</summary>
    public static readonly string Secret = new('s', 40);

    /// <summary>A second test-only secret for rotation tests.</summary>
    public static readonly string PreviousSecret = new('p', 40);

    /// <summary>A fixed "now" for deterministic tests: 2027-01-15T08:00:00Z.</summary>
    public static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    public static string Timestamp(DateTimeOffset at) => at.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

    public static string Sign(string secret, DateTimeOffset at, byte[] body) => WebhookSignature.Compute(secret, at.ToUnixTimeSeconds(), body);
}

/// <summary>A clock that only moves when a test moves it.</summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public ManualTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void Advance(TimeSpan delta) => _utcNow += delta;
}

/// <summary>A minimal endpoint route builder, so endpoints can be invoked without a test server.</summary>
internal sealed class TestEndpointRouteBuilder : IEndpointRouteBuilder
{
    public TestEndpointRouteBuilder(IServiceProvider serviceProvider) => ServiceProvider = serviceProvider;

    public IServiceProvider ServiceProvider { get; }

    public ICollection<EndpointDataSource> DataSources { get; } = new List<EndpointDataSource>();

    public IApplicationBuilder CreateApplicationBuilder() => new ApplicationBuilder(ServiceProvider);
}

/// <summary>An integration event used as a webhook body in tests.</summary>
public sealed record PartnerPaymentEvent : IntegrationEvent
{
    public string OrderId { get; init; } = string.Empty;
}
