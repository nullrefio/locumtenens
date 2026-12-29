using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;

public interface ITokenService
{
    (string AccessToken, DateTime ExpiresAtUtc) Create(Guid userId, string email, string role);
}

/// <summary>
/// Issues locally-signed JWTs — no third-party identity provider is involved. Tokens are verified
/// on every request by the JwtBearer middleware in <c>Nullref.LocumTenens.WebsiteApi.Startup</c>
/// using the same <see cref="JwtSettings"/>. Both <c>ClinicianService</c> and
/// <c>FacilityUserService</c> call this to mint the bearer token the caller presents on
/// <c>[Authorize]</c> actions.
/// </summary>
/// <remarks>
/// The token carries exactly one <c>ClaimTypes.Role</c> claim — the only discriminator between the
/// two login-able account types — which the middleware maps straight onto
/// <c>[Authorize(Roles = ...)]</c>. It carries no facility id and no permissions: every service
/// re-derives those from the user id, so a stale token can never carry stale authority.
/// </remarks>
[ScopedLifetime]
public class TokenService : ITokenService
{
    public const string ClinicianRole = "clinician";
    public const string FacilityRole = "facility";

    private readonly JwtSettings _settings;

    public TokenService(JwtSettings settings)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    public (string AccessToken, DateTime ExpiresAtUtc) Create(Guid userId, string email, string role)
    {
        var expiresAtUtc = DateTime.UtcNow.AddDays(_settings.ExpirationDays <= 0 ? 30 : _settings.ExpirationDays);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, role),
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAtUtc);
    }
}
