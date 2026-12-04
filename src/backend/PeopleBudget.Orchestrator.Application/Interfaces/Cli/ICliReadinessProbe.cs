using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Verifica se uma CLI esta instalada e autenticada na maquina onde o backend
/// roda. NAO existe um comando unico: cada CLI expoe (ou nao) status de forma
/// diferente — claude e codex tem subcomando; copilot e gemini exigem
/// heuristica de env/arquivo de credencial.
/// </summary>
public interface ICliReadinessProbe
{
  /// <summary>Probe da CLI informada (claude/codex/copilot/gemini).</summary>
  Task<CliReadiness> ProbeAsync(string cliTool, CancellationToken ct = default);
}
