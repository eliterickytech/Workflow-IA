using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace PeopleBudget.Orchestrator.IntegrationTests;

public class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
  public const string SchemeName = "TestScheme";
  public static PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project Project { get; } =
    PeopleBudget.Orchestrator.Domain.Aggregates.Project.Project.Create(
      "Integration context", "integration-context", "Projeto do usuario autenticado nos testes", Guid.Empty);

  public TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : base(options, logger, encoder) { }

  protected override Task<AuthenticateResult> HandleAuthenticateAsync()
  {
    var claims = new[]
    {
      new Claim(ClaimTypes.Name, "integration-test"),
      new Claim(ClaimTypes.Role, "api-user"),
      new Claim("scope", "orchestrator:full"),
      // Vinculo de projeto do usuario de teste. Endpoints por projeto (ex.:
      // estimation-rule, roi-settings) exigem esse claim; sem ele retornam 400.
      new Claim("projectId", Project.Id.Value.ToString()),
      new Claim("globalAdmin", "true")
    };

    var identity = new ClaimsIdentity(claims, SchemeName);
    var principal = new ClaimsPrincipal(identity);
    var ticket = new AuthenticationTicket(principal, SchemeName);

    return Task.FromResult(AuthenticateResult.Success(ticket));
  }
}
