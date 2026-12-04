using PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Tools;

public static class ConfigLoader
{
  private static readonly IReadOnlyDictionary<string, string> DefaultEndpoints =
    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
      ["local"] = "http://localhost:6678",
      ["hml"] = "https://orchestrator-hml.totvs-rh.internal",
      ["prod"] = "https://orchestrator.totvs-rh.internal",
    };

  public static TrackingConfig Load(string? installedApiBaseUrl = null)
  {
    var environment = (Environment.GetEnvironmentVariable("PEOPLEBUDGET_ENV") ?? "local").ToLowerInvariant();
    var endpoints = new Dictionary<string, string>(DefaultEndpoints, StringComparer.OrdinalIgnoreCase);
    var baseUrlOverride = installedApiBaseUrl ?? Environment.GetEnvironmentVariable("PEOPLEBUDGET_BASE_URL");
    if (!string.IsNullOrWhiteSpace(baseUrlOverride))
      endpoints[environment] = baseUrlOverride.TrimEnd('/');

    var api = new ApiSettings(
      BasePath: "/api/executions",
      HealthPath: "/health",
      StartCommand: "dotnet run --project "
        + "src/backend/PeopleBudget.Orchestrator.API/PeopleBudget.Orchestrator.API.csproj "
        + "--urls http://localhost:6678",
      StartupTimeoutSeconds: 60,
      LocalAutoStart: true);

    return new TrackingConfig(environment, endpoints, api);
  }
}
