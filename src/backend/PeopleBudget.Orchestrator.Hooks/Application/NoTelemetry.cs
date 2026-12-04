using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Application;

/// <summary>
/// Telemetria desligada, para sessao sem harness. A telemetria vai para a API do orquestrador;
/// sem harness a API nao esta no ar, e cada evento pagaria uma tentativa de conexao a toa.
/// </summary>
public sealed class NoTelemetry : ITelemetrySink
{
  /// <summary>Instancia unica: nao guarda estado.</summary>
  public static readonly NoTelemetry Instance = new();

  public void Record(string hookName, string status, string? output, string? error,
    DateTimeOffset startedAt, string? sessionId = null)
  {
  }
}
