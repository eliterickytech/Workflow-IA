using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PeopleBudget.Orchestrator.Application.Interfaces.Auth;
using PeopleBudget.Orchestrator.Application.Models.Auth;
using PeopleBudget.Orchestrator.Application.Authorization;
using PeopleBudget.Orchestrator.Web.Configuration;

namespace PeopleBudget.Orchestrator.Web.Authentication;

public class JwtTokenService : IJwtTokenService
{
  private readonly JwtSettings _settings;

  public JwtTokenService(IOptions<JwtSettings> settings)
  {
    _settings = settings.Value;
  }

  public int ExpiresInSeconds => _settings.ExpirationMinutes * 60;

  public string GenerateToken(string userId, string email, string displayName, string role, string? projectId = null, bool isGlobalAdmin = false, string? profile = null, bool neverExpires = false)
  {
    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Secret));
    var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

    var claims = new List<Claim>
    {
      new(ClaimTypes.NameIdentifier, userId),
      new(ClaimTypes.Email, email),
      new(ClaimTypes.Name, displayName),
      new(ClaimTypes.Role, role),
      new("scope", "orchestrator:full")
    };
    if (!string.IsNullOrEmpty(projectId))
      claims.Add(new Claim("projectId", projectId));
    if (isGlobalAdmin)
      claims.Add(new Claim("globalAdmin", "true"));
    if (!string.IsNullOrEmpty(profile))
      claims.Add(new Claim(ProfileResolver.ProfileClaimType, profile));

    var token = new JwtSecurityToken(
      issuer: _settings.Issuer,
      audience: _settings.Audience,
      claims: claims,
      expires: neverExpires ? null : DateTime.UtcNow.AddMinutes(_settings.ExpirationMinutes),
      signingCredentials: credentials);

    return new JwtSecurityTokenHandler().WriteToken(token);
  }
}
