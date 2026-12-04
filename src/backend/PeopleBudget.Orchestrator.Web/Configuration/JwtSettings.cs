namespace PeopleBudget.Orchestrator.Web.Configuration;

public sealed class JwtSettings
{
  public const string SectionName = "Jwt";

  public string Secret { get; init; } = string.Empty;
  public string Issuer { get; init; } = "PeopleBudget.Orchestrator";
  public string Audience { get; init; } = "PeopleBudget.Orchestrator.Clients";
  public int ExpirationMinutes { get; init; } = 60;
}
