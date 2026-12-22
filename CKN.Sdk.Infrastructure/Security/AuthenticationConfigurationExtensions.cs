using System;
using System.Text;
using CKN.Sdk.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;
using Microsoft.IdentityModel.Tokens;

namespace CKN.Sdk.Infrastructure.Security;

/// <summary>
/// Registers authentication schemes selected by feature flags (local JWT, Entra ID placeholder, Keycloak).
/// </summary>
public static class AuthenticationConfigurationExtensions
{
    /// <summary>The minimum length of the HMAC-SHA256 signing key in bytes (256 bits, RFC 7518 §3.2).</summary>
    public const int MinimumSecretKeyBytes = 32;

    /// <summary>
    /// Adds JWT bearer authentication for the schemes enabled through feature management.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The same service collection.</returns>
    /// <exception cref="InvalidOperationException">
    /// Local authentication is enabled but <c>JwtSettings:SecretKey</c>, <c>JwtSettings:Issuer</c> or
    /// <c>JwtSettings:Audience</c> is missing, or the key is shorter than <see cref="MinimumSecretKeyBytes"/>.
    /// The application must fail at startup instead of falling back to a built-in key (SEC-02).
    /// </exception>
    public static IServiceCollection AddCKNAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddScoped<JwtTokenGenerator>();

        // Feature flags decide which schemes exist; they are evaluated once at registration time.
        var featureManager = services.BuildServiceProvider().GetRequiredService<IFeatureManager>();

        var authBuilder = services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        });

        if (featureManager.IsEnabledAsync("LocalAuth").GetAwaiter().GetResult())
        {
            var settings = ReadLocalJwtSettings(configuration.GetSection("JwtSettings"));

            authBuilder.AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = settings.Issuer,
                    ValidAudience = settings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(settings.Key)
                };
            });
        }

        // Entra ID: reserved for a Microsoft Identity Web integration; no scheme is registered yet.

        if (featureManager.IsEnabledAsync("KeycloakAuth").GetAwaiter().GetResult())
        {
            var keycloakSettings = configuration.GetSection("Keycloak");
            var requireHttps = keycloakSettings.GetValue<bool>("RequireHttpsMetadata", false);

            authBuilder.AddJwtBearer("Keycloak", options =>
            {
                options.Authority = keycloakSettings["Authority"];
                options.Audience = keycloakSettings["Audience"];
                options.RequireHttpsMetadata = requireHttps;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = keycloakSettings["Authority"],
                    ValidateAudience = true,
                    ValidAudience = keycloakSettings["Audience"],
                    ValidateLifetime = true
                };
            });
        }

        services.AddAuthorization(options =>
        {
            var defaultPolicyBuilder = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder(
                JwtBearerDefaults.AuthenticationScheme,
                "Keycloak");

            defaultPolicyBuilder = defaultPolicyBuilder.RequireAuthenticatedUser();
            options.DefaultPolicy = defaultPolicyBuilder.Build();
        });

        return services;
    }

    private static (byte[] Key, string Issuer, string Audience) ReadLocalJwtSettings(IConfigurationSection jwtSettings)
    {
        var secretKey = jwtSettings["SecretKey"];
        if (string.IsNullOrWhiteSpace(secretKey))
        {
            throw new InvalidOperationException(
                "LocalAuth is enabled but JwtSettings:SecretKey is not configured. Provide it through a secret store or environment variable; no built-in key exists.");
        }

        var keyBytes = Encoding.UTF8.GetBytes(secretKey);
        if (keyBytes.Length < MinimumSecretKeyBytes)
        {
            throw new InvalidOperationException(
                $"JwtSettings:SecretKey must be at least {MinimumSecretKeyBytes} bytes long for HMAC-SHA256.");
        }

        var issuer = jwtSettings["Issuer"];
        var audience = jwtSettings["Audience"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException("LocalAuth is enabled but JwtSettings:Issuer or JwtSettings:Audience is not configured.");
        }

        return (keyBytes, issuer, audience);
    }
}
