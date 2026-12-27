using System.Text;
using CKN.Sdk.Messaging.Webhooks;
using FluentAssertions;
using static CKN.Sdk.Tests.Messaging.WebhookTestSupport;

namespace CKN.Sdk.Tests.Messaging;

/// <summary>SEC-10 tests for the webhook signature scheme: signature, timestamp tolerance and replay protection.</summary>
public class WebhookSignatureVerifierTests
{
    private static readonly byte[] Body = Encoding.UTF8.GetBytes("{\"OrderId\":\"A-1\"}");

    private readonly ManualTimeProvider _time = new(Now);
    private readonly WebhookSignatureOptions _options = new() { Secret = WebhookTestSupport.Secret };
    private readonly WebhookSignatureVerifier _verifier;

    public WebhookSignatureVerifierTests()
    {
        _verifier = new WebhookSignatureVerifier(new InMemoryWebhookReplayCache(_time), _time);
    }

    [Fact]
    public async Task VerifyAsync_WithValidRequest_ReturnsValid()
    {
        var result = await _verifier.VerifyAsync(Body, Sign(WebhookTestSupport.Secret, Now, Body), Timestamp(Now), _options);

        result.Should().Be(WebhookVerificationResult.Valid);
    }

    [Fact]
    public async Task VerifyAsync_WithUppercaseHexWithoutPrefix_ReturnsValid()
    {
        var signature = Sign(WebhookTestSupport.Secret, Now, Body)[WebhookSignature.SchemePrefix.Length..].ToUpperInvariant();

        var result = await _verifier.VerifyAsync(Body, signature, Timestamp(Now), _options);

        result.Should().Be(WebhookVerificationResult.Valid);
    }

    [Fact]
    public async Task VerifyAsync_WithTamperedBody_ReturnsInvalidSignature()
    {
        var signature = Sign(WebhookTestSupport.Secret, Now, Body);
        var tampered = Encoding.UTF8.GetBytes("{\"OrderId\":\"A-2\"}");

        var result = await _verifier.VerifyAsync(tampered, signature, Timestamp(Now), _options);

        result.Should().Be(WebhookVerificationResult.InvalidSignature);
    }

    [Fact]
    public async Task VerifyAsync_WithChangedTimestamp_ReturnsInvalidSignature()
    {
        // The timestamp is part of the signed content: moving it to dodge the replay window must break the signature.
        var signature = Sign(WebhookTestSupport.Secret, Now, Body);

        var result = await _verifier.VerifyAsync(Body, signature, Timestamp(Now.AddSeconds(1)), _options);

        result.Should().Be(WebhookVerificationResult.InvalidSignature);
    }

    [Fact]
    public async Task VerifyAsync_WithWrongSecret_ReturnsInvalidSignature()
    {
        var signature = Sign(new string('x', 40), Now, Body);

        var result = await _verifier.VerifyAsync(Body, signature, Timestamp(Now), _options);

        result.Should().Be(WebhookVerificationResult.InvalidSignature);
    }

    [Theory]
    [InlineData(null, "1800000000")]
    [InlineData("sha256=00", null)]
    [InlineData("", "1800000000")]
    [InlineData("sha256=00", "")]
    public async Task VerifyAsync_WithMissingHeader_ReturnsMissingHeaders(string? signature, string? timestamp)
    {
        var result = await _verifier.VerifyAsync(Body, signature, timestamp, _options);

        result.Should().Be(WebhookVerificationResult.MissingHeaders);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-1")]
    [InlineData("+1800000000")]
    [InlineData(" 1800000000")]
    [InlineData("1800000000.5")]
    [InlineData("1e9")]
    [InlineData("253402300800")]
    [InlineData("99999999999999999999999")]
    public async Task VerifyAsync_WithMalformedTimestamp_ReturnsMalformedTimestamp(string timestamp)
    {
        var result = await _verifier.VerifyAsync(Body, Sign(WebhookTestSupport.Secret, Now, Body), timestamp, _options);

        result.Should().Be(WebhookVerificationResult.MalformedTimestamp);
    }

    [Theory]
    [InlineData("sha256=")]
    [InlineData("sha256=abc")]
    [InlineData("sha256=zz00000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("md5=0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("sha256=00000000000000000000000000000000000000000000000000000000000000000")]
    public async Task VerifyAsync_WithMalformedSignature_ReturnsMalformedSignature(string signature)
    {
        var result = await _verifier.VerifyAsync(Body, signature, Timestamp(Now), _options);

        result.Should().Be(WebhookVerificationResult.MalformedSignature);
    }

    [Fact]
    public async Task VerifyAsync_WithExpiredTimestamp_ReturnsOutsideTolerance()
    {
        var signedAt = Now - _options.TimestampTolerance - TimeSpan.FromSeconds(1);

        var result = await _verifier.VerifyAsync(Body, Sign(WebhookTestSupport.Secret, signedAt, Body), Timestamp(signedAt), _options);

        result.Should().Be(WebhookVerificationResult.TimestampOutsideTolerance);
    }

    [Fact]
    public async Task VerifyAsync_WithFutureTimestamp_ReturnsOutsideTolerance()
    {
        var signedAt = Now + _options.TimestampTolerance + TimeSpan.FromSeconds(1);

        var result = await _verifier.VerifyAsync(Body, Sign(WebhookTestSupport.Secret, signedAt, Body), Timestamp(signedAt), _options);

        result.Should().Be(WebhookVerificationResult.TimestampOutsideTolerance);
    }

    [Fact]
    public async Task VerifyAsync_AtToleranceBoundary_ReturnsValid()
    {
        var signedAt = Now - _options.TimestampTolerance;

        var result = await _verifier.VerifyAsync(Body, Sign(WebhookTestSupport.Secret, signedAt, Body), Timestamp(signedAt), _options);

        result.Should().Be(WebhookVerificationResult.Valid);
    }

    [Fact]
    public async Task VerifyAsync_WithReplayedRequest_ReturnsReplayed()
    {
        var signature = Sign(WebhookTestSupport.Secret, Now, Body);
        await _verifier.VerifyAsync(Body, signature, Timestamp(Now), _options);

        _time.Advance(TimeSpan.FromMinutes(2));
        var replay = await _verifier.VerifyAsync(Body, signature, Timestamp(Now), _options);

        replay.Should().Be(WebhookVerificationResult.Replayed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(500)]
    [InlineData(999)]
    public async Task VerifyAsync_WithReplayInLastSecondOfWindow_ReturnsReplayed(int milliseconds)
    {
        // Timestamps have whole-second precision, so a request stays acceptable until the tolerance second has fully passed.
        var signature = Sign(WebhookTestSupport.Secret, Now, Body);
        await _verifier.VerifyAsync(Body, signature, Timestamp(Now), _options);
        _time.Advance(_options.TimestampTolerance + TimeSpan.FromMilliseconds(milliseconds));

        var replay = await _verifier.VerifyAsync(Body, signature, Timestamp(Now), _options);

        replay.Should().Be(WebhookVerificationResult.Replayed);
    }

    [Fact]
    public async Task VerifyAsync_WithReplayAfterWindow_IsStillRejected()
    {
        var signature = Sign(WebhookTestSupport.Secret, Now, Body);
        await _verifier.VerifyAsync(Body, signature, Timestamp(Now), _options);

        // Once the replay cache may forget the entry, the timestamp check rejects the request instead.
        _time.Advance(_options.TimestampTolerance + TimeSpan.FromSeconds(1));
        var replay = await _verifier.VerifyAsync(Body, signature, Timestamp(Now), _options);

        replay.Should().Be(WebhookVerificationResult.TimestampOutsideTolerance);
    }

    [Fact]
    public async Task VerifyAsync_WithPreviousSecretDuringRotation_ReturnsValid()
    {
        _options.PreviousSecret = WebhookTestSupport.PreviousSecret;

        var result = await _verifier.VerifyAsync(Body, Sign(WebhookTestSupport.PreviousSecret, Now, Body), Timestamp(Now), _options);

        result.Should().Be(WebhookVerificationResult.Valid);
    }

    [Fact]
    public async Task VerifyAsync_WithPreviousSecretAfterRotation_ReturnsInvalidSignature()
    {
        var result = await _verifier.VerifyAsync(Body, Sign(WebhookTestSupport.PreviousSecret, Now, Body), Timestamp(Now), _options);

        result.Should().Be(WebhookVerificationResult.InvalidSignature);
    }

    [Fact]
    public async Task VerifyAsync_WithoutSecret_Throws()
    {
        var act = async () => await _verifier.VerifyAsync(Body, "sha256=00", Timestamp(Now), new WebhookSignatureOptions());

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*Secret*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    public void GetValidationErrors_WithMissingOrShortSecret_ReportsProblem(string secret)
    {
        var options = new WebhookSignatureOptions { Secret = secret };

        options.GetValidationErrors().Should().ContainSingle().Which.Should().Contain("Secret");
    }

    [Fact]
    public void GetValidationErrors_WithOutOfRangeLimits_ReportsEachProblem()
    {
        var options = new WebhookSignatureOptions
        {
            Secret = WebhookTestSupport.Secret,
            PreviousSecret = "short",
            TimestampTolerance = TimeSpan.FromHours(1),
            MaxBodyBytes = 0,
            SignatureHeaderName = " "
        };

        options.GetValidationErrors().Should().HaveCount(4);
    }

    [Fact]
    public void Compute_ProducesKnownVector()
    {
        // Fixed vector so other senders (any language) can check their implementation:
        // HMAC-SHA256(key = 40 x 's', message = "1800000000." + body).
        var signature = WebhookSignature.Compute(WebhookTestSupport.Secret, 1_800_000_000, Body);

        using var hmac = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes(WebhookTestSupport.Secret));
        var expected = hmac.ComputeHash(Encoding.UTF8.GetBytes("1800000000.{\"OrderId\":\"A-1\"}"));
        signature.Should().Be("sha256=" + Convert.ToHexString(expected).ToLowerInvariant());
    }

    [Fact]
    public void Compute_WithNegativeTimestamp_Throws()
    {
        var act = () => WebhookSignature.Compute(WebhookTestSupport.Secret, -1, Body);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
