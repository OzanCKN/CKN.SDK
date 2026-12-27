using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using CKN.Sdk.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace CKN.Sdk.Infrastructure.Security;

/// <summary>
/// Creates HMAC-SHA256 signed access tokens for local users from the <c>JwtSettings</c> configuration section.
/// </summary>
public class JwtTokenGenerator
{
    private readonly IConfiguration _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="JwtTokenGenerator"/> class.
    /// </summary>
    /// <param name="configuration">The application configuration.</param>
    public JwtTokenGenerator(IConfiguration configuration)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    /// <summary>
    /// Creates a token that is valid for two hours.
    /// </summary>
    /// <param name="user">The user the token identifies.</param>
    /// <param name="roles">The roles to include as claims.</param>
    /// <returns>The signed token.</returns>
    /// <exception cref="InvalidOperationException">
    /// <c>JwtSettings:SecretKey</c>, <c>JwtSettings:Issuer</c> or <c>JwtSettings:Audience</c> is missing, or the key is
    /// shorter than <see cref="AuthenticationConfigurationExtensions.MinimumSecretKeyBytes"/> or revoked. There is no
    /// built-in key (SEC-02).
    /// </exception>
    public string GenerateToken(ApplicationUser user, IList<string> roles)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(roles);

        // Read on every call: a key changed in a reloadable configuration source applies to the next token.
        var settings = LocalJwtSettings.Read(_configuration);

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("firstName", user.FirstName),
            new Claim("lastName", user.LastName)
        };

        if (user.TenantId.HasValue)
        {
            claims.Add(new Claim("tenantId", user.TenantId.Value.ToString()));
        }

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: new SigningCredentials(settings.SigningKey, SecurityAlgorithms.HmacSha256)
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
