using CKN.Sdk.Infrastructure.Security;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;
using Xunit;

namespace CKN.Sdk.Tests.Infrastructure;

/// <summary>
/// SEC-02 regression tests: local JWT authentication must fail at startup without a configured key.
/// </summary>
public class AuthenticationConfigurationTests
{
    private const string ValidKey = "0123456789abcdef0123456789abcdef-test-only";

    [Fact]
    public void AddCKNAuthentication_WithoutSecretKey_ShouldThrow()
    {
        var services = CreateServices(new Dictionary<string, string?>
        {
            ["JwtSettings:Issuer"] = "issuer",
            ["JwtSettings:Audience"] = "audience"
        }, out var configuration);

        var act = () => services.AddCKNAuthentication(configuration);

        act.Should().Throw<InvalidOperationException>().WithMessage("*SecretKey*");
    }

    [Fact]
    public void AddCKNAuthentication_WithShortSecretKey_ShouldThrow()
    {
        var services = CreateServices(new Dictionary<string, string?>
        {
            ["JwtSettings:SecretKey"] = "too-short",
            ["JwtSettings:Issuer"] = "issuer",
            ["JwtSettings:Audience"] = "audience"
        }, out var configuration);

        var act = () => services.AddCKNAuthentication(configuration);

        act.Should().Throw<InvalidOperationException>().WithMessage("*at least*");
    }

    [Fact]
    public void AddCKNAuthentication_WithoutIssuer_ShouldThrow()
    {
        var services = CreateServices(new Dictionary<string, string?>
        {
            ["JwtSettings:SecretKey"] = ValidKey,
            ["JwtSettings:Audience"] = "audience"
        }, out var configuration);

        var act = () => services.AddCKNAuthentication(configuration);

        act.Should().Throw<InvalidOperationException>().WithMessage("*Issuer*");
    }

    [Fact]
    public void AddCKNAuthentication_WithCompleteSettings_ShouldRegister()
    {
        var services = CreateServices(new Dictionary<string, string?>
        {
            ["JwtSettings:SecretKey"] = ValidKey,
            ["JwtSettings:Issuer"] = "issuer",
            ["JwtSettings:Audience"] = "audience"
        }, out var configuration);

        var act = () => services.AddCKNAuthentication(configuration);

        act.Should().NotThrow();
    }

    private static ServiceCollection CreateServices(Dictionary<string, string?> values, out IConfiguration configuration)
    {
        values["FeatureManagement:LocalAuth"] = "true";
        configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddFeatureManagement();
        return services;
    }
}
