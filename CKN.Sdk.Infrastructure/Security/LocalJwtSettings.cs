using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace CKN.Sdk.Infrastructure.Security;

/// <summary>
/// The validated <c>JwtSettings</c> section. Token creation and token validation both read their key here, so neither
/// can fall back to a built-in value (SEC-02).
/// </summary>
internal sealed class LocalJwtSettings
{
    /// <summary>The configuration section that holds the settings.</summary>
    internal const string SectionName = "JwtSettings";

    // SHA-256 of the fallback key that packages up to 0.0.0-alpha.0.55 embedded. The key is public knowledge, so it is
    // refused even when it is configured on purpose. Only the hash is stored: the key itself must not ship again.
    private static readonly byte[] RevokedKeyHash =
        Convert.FromHexString("647D5F20A059B585005FCEA334245A7DA57A032F3102EB1126FB60C4E897B933");

    private LocalJwtSettings(SymmetricSecurityKey signingKey, string issuer, string audience)
    {
        SigningKey = signingKey;
        Issuer = issuer;
        Audience = audience;
    }

    internal SymmetricSecurityKey SigningKey { get; }

    internal string Issuer { get; }

    internal string Audience { get; }

    /// <summary>Reads and validates the settings.</summary>
    /// <exception cref="InvalidOperationException">A value is missing, or the key is too short or revoked.</exception>
    internal static LocalJwtSettings Read(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var secretKey = section["SecretKey"];
        if (string.IsNullOrWhiteSpace(secretKey))
        {
            throw new InvalidOperationException(
                "JwtSettings:SecretKey is not configured. Provide it through a secret store or environment variable; no built-in key exists.");
        }

        var keyBytes = Encoding.UTF8.GetBytes(secretKey);
        if (keyBytes.Length < AuthenticationConfigurationExtensions.MinimumSecretKeyBytes)
        {
            throw new InvalidOperationException(
                $"JwtSettings:SecretKey must be at least {AuthenticationConfigurationExtensions.MinimumSecretKeyBytes} bytes long for HMAC-SHA256.");
        }

        if (SHA256.HashData(keyBytes).AsSpan().SequenceEqual(RevokedKeyHash))
        {
            throw new InvalidOperationException(
                "JwtSettings:SecretKey is the revoked fallback key of earlier CKN.Sdk.Infrastructure packages. It is public; generate a new random key.");
        }

        var issuer = section["Issuer"];
        var audience = section["Audience"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException("JwtSettings:Issuer or JwtSettings:Audience is not configured.");
        }

        return new LocalJwtSettings(new SymmetricSecurityKey(keyBytes), issuer, audience);
    }
}
