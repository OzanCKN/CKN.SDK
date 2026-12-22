using CKN.Sdk.Messaging.Webhooks;
using FluentAssertions;
using static CKN.Sdk.Tests.Messaging.WebhookTestSupport;

namespace CKN.Sdk.Tests.Messaging;

public class InMemoryWebhookReplayCacheTests
{
    private readonly ManualTimeProvider _time = new(Now);

    [Fact]
    public async Task TryRegisterAsync_WithSameSignature_RejectsSecondRegistration()
    {
        var cache = new InMemoryWebhookReplayCache(_time);

        (await cache.TryRegisterAsync("A", Now.AddMinutes(5))).Should().BeTrue();
        (await cache.TryRegisterAsync("A", Now.AddMinutes(5))).Should().BeFalse();
    }

    [Fact]
    public async Task TryRegisterAsync_AfterExpiry_ForgetsEntry()
    {
        var cache = new InMemoryWebhookReplayCache(_time);
        await cache.TryRegisterAsync("A", Now.AddMinutes(5));

        _time.Advance(TimeSpan.FromMinutes(5));

        (await cache.TryRegisterAsync("B", Now.AddMinutes(10))).Should().BeTrue();
        cache.Count.Should().Be(1, "the expired entry is removed on the next insert");
    }

    [Fact]
    public async Task TryRegisterAsync_WhenFull_FailsClosedUntilEntriesExpire()
    {
        var cache = new InMemoryWebhookReplayCache(_time, capacity: 2);
        await cache.TryRegisterAsync("A", Now.AddMinutes(1));
        await cache.TryRegisterAsync("B", Now.AddMinutes(2));

        (await cache.TryRegisterAsync("C", Now.AddMinutes(3))).Should().BeFalse();

        _time.Advance(TimeSpan.FromMinutes(1));
        (await cache.TryRegisterAsync("C", Now.AddMinutes(3))).Should().BeTrue();
    }

    [Fact]
    public void Constructor_WithInvalidArguments_Throws()
    {
        var withoutClock = () => new InMemoryWebhookReplayCache(null!);
        var withoutCapacity = () => new InMemoryWebhookReplayCache(_time, 0);

        withoutClock.Should().Throw<ArgumentNullException>();
        withoutCapacity.Should().Throw<ArgumentOutOfRangeException>();
    }
}
