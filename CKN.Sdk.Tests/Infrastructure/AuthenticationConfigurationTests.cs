using System.IdentityModel.Tokens.Jwt;
using System.Text;
using CKN.Sdk.Infrastructure.Identity;
using CKN.Sdk.Infrastructure.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace CKN.Sdk.Tests.Infrastructure;

/// <summary>
/// SEC-02 regression tests: no path may sign or accept a token with a built-in key, and unsafe settings stop the application.
/// </summary>
public class AuthenticationConfigurationTests
{
    private const string ValidKey = "0123456789abcdef0123456789abcdef-test-only";

    /// <summary>The key that packages up to 0.0.0-alpha.0.55 embedded. It is public, so it must never be usable again.</summary>
    private const string RevokedFallbackKey = "SUPER_SECRET_FALLBACK_KEY_MAKE_SURE_ITS_LONG_ENOUGH_FOR_HMAC256";

    [Fact]
    public void AddCKNAuthentication_WithoutSecretKey_ShouldThrow()
    {
        var services = CreateServices(new Dictionary<string, string?>
        {
            ["FeatureManagement:LocalAuth"] = "true",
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
            ["FeatureManagement:LocalAuth"] = "true",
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
            ["FeatureManagement:LocalAuth"] = "true",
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
            ["FeatureManagement:LocalAuth"] = "true",
            ["JwtSettings:SecretKey"] = ValidKey,
            ["JwtSettings:Issuer"] = "issuer",
            ["JwtSettings:Audience"] = "audience"
        }, out var configuration);

        var act = () => services.AddCKNAuthentication(configuration);

        act.Should().NotThrow();
    }

    [Fact]
    public void AddCKNAuthentication_WithRevokedFallbackKey_ShouldThrow()
    {
        var services = CreateServices(LocalSettings(RevokedFallbackKey), out var configuration);

        var act = () => services.AddCKNAuthentication(configuration);

        act.Should().Throw<InvalidOperationException>().WithMessage("*revoked*")
            .Which.Message.Should().NotContain(RevokedFallbackKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GenerateToken_WithoutSecretKey_ShouldThrow(string? secretKey)
    {
        var generator = CreateGenerator(LocalSettings(secretKey));

        var act = () => generator.GenerateToken(CreateUser(), []);

        act.Should().Throw<InvalidOperationException>().WithMessage("*SecretKey*");
    }

    [Fact]
    public void GenerateToken_WithRevokedFallbackKey_ShouldThrow()
    {
        var generator = CreateGenerator(LocalSettings(RevokedFallbackKey));

        var act = () => generator.GenerateToken(CreateUser(), []);

        act.Should().Throw<InvalidOperationException>().WithMessage("*revoked*");
    }

    [Theory]
    [InlineData("JwtSettings:Issuer")]
    [InlineData("JwtSettings:Audience")]
    public void GenerateToken_WithoutIssuerOrAudience_ShouldThrow(string missing)
    {
        var settings = LocalSettings(ValidKey);
        settings.Remove(missing);
        var generator = CreateGenerator(settings);

        var act = () => generator.GenerateToken(CreateUser(), []);

        act.Should().Throw<InvalidOperationException>().WithMessage("*Issuer*Audience*");
    }

    [Fact]
    public async Task DefaultPolicy_WithOnlyLocalAuth_AcceptsGeneratedToken()
    {
        var provider = BuildProvider(LocalSettings(ValidKey));
        var token = provider.CreateScope().ServiceProvider.GetRequiredService<JwtTokenGenerator>()
            .GenerateToken(CreateUser(), ["Admin"]);

        var result = await AuthenticateWithDefaultPolicyAsync(provider, token);

        result.Succeeded.Should().BeTrue();
        result.Principal!.IsInRole("Admin").Should().BeTrue();
    }

    [Fact]
    public async Task DefaultPolicy_WithOnlyLocalAuth_RejectsTokenForgedWithRevokedKey()
    {
        var provider = BuildProvider(LocalSettings(ValidKey));
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(RevokedFallbackKey)), SecurityAlgorithms.HmacSha256);
        var forged = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "issuer", "audience", expires: DateTime.UtcNow.AddHours(1), signingCredentials: credentials));

        var result = await AuthenticateWithDefaultPolicyAsync(provider, forged);

        result.Succeeded.Should().BeFalse();
    }

    [Fact]
    public async Task DefaultPolicy_WithOnlyKeycloakAuth_UsesOnlyKeycloak()
    {
        var provider = BuildProvider(KeycloakSettings("https://id.example.com/realms/ckn"));

        var policy = await provider.GetRequiredService<IAuthorizationPolicyProvider>().GetDefaultPolicyAsync();

        policy.AuthenticationSchemes.Should().Equal("Keycloak");
    }

    [Fact]
    public async Task DefaultPolicy_WithBothSchemes_AcceptsEither()
    {
        var settings = KeycloakSettings("https://id.example.com/realms/ckn");
        foreach (var (key, value) in LocalSettings(ValidKey))
        {
            settings[key] = value;
        }

        var provider = BuildProvider(settings);

        var policy = await provider.GetRequiredService<IAuthorizationPolicyProvider>().GetDefaultPolicyAsync();

        policy.AuthenticationSchemes.Should().Equal(JwtBearerDefaults.AuthenticationScheme, "Keycloak");
    }

    [Fact]
    public void Keycloak_RequiresHttpsMetadataByDefault()
    {
        var provider = BuildProvider(KeycloakSettings("https://id.example.com/realms/ckn"));

        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("Keycloak");

        options.RequireHttpsMetadata.Should().BeTrue();
    }

    [Fact]
    public void Keycloak_WithHttpAuthority_ShouldThrowAtStartup()
    {
        var services = CreateServices(KeycloakSettings("http://id.example.com/realms/ckn"), out var configuration);

        var act = () => services.AddCKNAuthentication(configuration);

        act.Should().Throw<InvalidOperationException>().WithMessage("*https*RequireHttpsMetadata*");
    }

    [Fact]
    public void Keycloak_WithExplicitOptOut_AllowsHttpForLocalDevelopment()
    {
        var settings = KeycloakSettings("http://localhost:8080/realms/ckn");
        settings["Keycloak:RequireHttpsMetadata"] = "false";
        var provider = BuildProvider(settings);

        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("Keycloak");

        options.RequireHttpsMetadata.Should().BeFalse();
    }

    private static Dictionary<string, string?> LocalSettings(string? secretKey) => new()
    {
        ["FeatureManagement:LocalAuth"] = "true",
        ["JwtSettings:SecretKey"] = secretKey,
        ["JwtSettings:Issuer"] = "issuer",
        ["JwtSettings:Audience"] = "audience"
    };

    private static Dictionary<string, string?> KeycloakSettings(string authority) => new()
    {
        ["FeatureManagement:KeycloakAuth"] = "true",
        ["Keycloak:Authority"] = authority,
        ["Keycloak:Audience"] = "ckn-api"
    };

    private static JwtTokenGenerator CreateGenerator(Dictionary<string, string?> settings) =>
        new(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());

    private static ApplicationUser CreateUser() => new()
    {
        Id = Guid.NewGuid(),
        Email = "user@example.com",
        FirstName = "Test",
        LastName = "User"
    };

    private static ServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        var services = CreateServices(settings, out var configuration);
        services.AddLogging();
        services.AddCKNAuthentication(configuration);
        return services.BuildServiceProvider();
    }

    private static async Task<AuthenticateResult> AuthenticateWithDefaultPolicyAsync(IServiceProvider provider, string token)
    {
        using var scope = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Headers.Authorization = "Bearer " + token;
        var policy = await provider.GetRequiredService<IAuthorizationPolicyProvider>().GetDefaultPolicyAsync();
        return await provider.GetRequiredService<IPolicyEvaluator>().AuthenticateAsync(policy, context);
    }

    private static ServiceCollection CreateServices(Dictionary<string, string?> values, out IConfiguration configuration)
    {
        configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddFeatureManagement();
        return services;
    }
}
