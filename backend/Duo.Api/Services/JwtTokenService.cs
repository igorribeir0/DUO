using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Duo.Api.Contracts.Auth;
using Duo.Api.Helpers;
using Duo.Infrastructure.Identity;
using Microsoft.IdentityModel.Tokens;

namespace Duo.Api.Services;

public class JwtTokenService
{
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public AuthResponse GenerateToken(
        ApplicationUser user,
        string name)
    {
        var jwtKey = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException(
                "JWT Key nao configurada.");

        var issuer = _configuration["Jwt:Issuer"];

        var audience = _configuration["Jwt:Audience"];

        var expirationMinutes = _configuration
            .GetValue<int>("Jwt:ExpirationMinutes", 30);

        var now = DateTime.UtcNow;

        var expiration = now.AddMinutes(expirationMinutes);

        var claims = new List<Claim>
        {
            new Claim(AccountSession.ClaimType, AccountSession.Version(user.SecurityStamp)),
            new Claim(
                JwtRegisteredClaimNames.Sub,
                user.DomainUserId.ToString()),

            new Claim(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString()),

            new Claim(
                JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(now)
                    .ToUnixTimeSeconds()
                    .ToString(),
                ClaimValueTypes.Integer64)
        };

        var securityKey = new SymmetricSecurityKey(
            Convert.FromBase64String(jwtKey));

        var credentials = new SigningCredentials(
            securityKey,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: now,
            expires: expiration,
            signingCredentials: credentials);

        var accessToken = new JwtSecurityTokenHandler()
            .WriteToken(token);

        return new AuthResponse
        {
            UserId = user.DomainUserId,
            Name = name,
            Email = user.Email ?? string.Empty,
            AccessToken = accessToken,
            ExpiresAt = expiration
        };
    }
}
