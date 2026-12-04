namespace PeopleBudget.Orchestrator.Hooks.Application.Tools.Abstractions;

/// <summary>Bloco <c>tracking.api</c> do config.</summary>
public sealed record ApiSettings(
  string BasePath,
  string HealthPath,
  string? StartCommand,
  int StartupTimeoutSeconds,
  bool LocalAutoStart);

/// <summary>
/// Configuracao de ambiente do tracking — fonte unica
/// que substitui os <c>load_tracking_config</c>/<c>base_url</c> duplicados nos
/// .py. <see cref="BaseUrl"/> resolve <c>endpoints[environment]</c> (corrige o
/// DT-06: o <c>audit_activities.py</c> lia <c>tracking.base_url</c>, chave
/// inexistente, e sempre caia no default). Dado puro (sem IO) — vive na
/// Application; a leitura de arquivo fica no <c>ConfigLoader</c> (Infrastructure).
/// </summary>
public sealed record TrackingConfig(
  string Environment,
  IReadOnlyDictionary<string, string> Endpoints,
  ApiSettings Api)
{
  public const string DefaultBaseUrl = "http://localhost:6678";

  public string BaseUrl
    => (Endpoints.TryGetValue(Environment, out var url) && !string.IsNullOrWhiteSpace(url)
        ? url
        : DefaultBaseUrl).TrimEnd('/');
}
