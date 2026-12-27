using System;
using System.Collections.Generic;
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
    private const string KeycloakScheme = "Keycloak";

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
    /// <c>JwtSettings:Audience</c> is missing, or the key is shorter than <see cref="MinimumSecretKeyBytes"/> or
    /// revoked; or Keycloak is enabled with an authority that is not https while
    /// <c>Keycloak:RequireHttpsMetadata</c> is not <c>false</c>. The application must fail at startup instead of
    /// falling back to a built-in key or fetching signing keys over plain HTTP (SEC-02).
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

        // Only registered schemes may enter the default policy: an unknown scheme makes every [Authorize] request fail.
        var schemes = new List<string>(capacity: 2);

        if (featureManager.IsEnabledAsync("LocalAuth").GetAwaiter().GetResult())
        {
            var settings = LocalJwtSettings.Read(configuration);
            schemes.Add(JwtBearerDefaults.AuthenticationScheme);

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
                    IssuerSigningKey = settings.SigningKey
                };
            });
        }

        // Entra ID: reserved for a Microsoft Identity Web integration; no scheme is registered yet.

        if (featureManager.IsEnabledAsync("KeycloakAuth").GetAwaiter().GetResult())
        {
            var keycloakSettings = configuration.GetSection("Keycloak");
            var authority = keycloakSettings["Authority"];

            // The signing keys come from this address, so plain HTTP lets anyone on the path replace them.
            var requireHttps = keycloakSettings.GetValue("RequireHttpsMetadata", true);
            if (requireHttps && !string.IsNullOrEmpty(authority) && !authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Keycloak:Authority must use https. Set Keycloak:RequireHttpsMetadata to false only for local development.");
            }

            schemes.Add(KeycloakScheme);

            authBuilder.AddJwtBearer(KeycloakScheme, options =>
            {
                options.Authority = authority;
                options.Audience = keycloakSettings["Audience"];
                options.RequireHttpsMetadata = requireHttps;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = authority,
                    ValidateAudience = true,
                    ValidAudience = keycloakSettings["Audience"],
                    ValidateLifetime = true
                };
            });
        }

        services.AddAuthorization(options =>
        {
            var defaultPolicyBuilder = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder([.. schemes]);

            defaultPolicyBuilder = defaultPolicyBuilder.RequireAuthenticatedUser();
            options.DefaultPolicy = defaultPolicyBuilder.Build();
        });

        return services;
    }
}
