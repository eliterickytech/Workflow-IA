using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>
/// Tabela unica dos argumentos de AUTO-APROVACAO por CLI (RIC-158). Cada provider expoe um
/// flag diferente para o mesmo intento — "nao me pergunte, rode todas as ferramentas" — entao
/// nao existe um valor unico: mapeia-se o equivalente de cada CLI. Aplicado SOMENTE na
/// execucao (<c>BuildDirectArgs</c>), NUNCA no login (<c>BuildLoginArgs</c>). Vive em Application
/// para ser consumido pela Infrastructure (que nao referencia AgentFramework, onde ficam os
/// perfis de CLI). Compoe com o gate <c>ma-hooks</c> (<c>preToolUse</c>): o flag desliga o prompt
/// NATIVO da CLI, e o hook do PeopleBudget continua sendo quem aprova/nega.
/// </summary>
public static class CliAutoApprovalArgs
{
  /// <summary>Argumentos de auto-aprovacao para a CLI informada; vazio para CLIs desconhecidas.</summary>
  public static IReadOnlyList<string> For(string cliTool) =>
    (cliTool ?? string.Empty).Trim().ToLowerInvariant() switch
    {
      "claude" => new[] { "--dangerously-skip-permissions" },
      "codex" => new[] { "--dangerously-bypass-approvals-and-sandbox" },
      "copilot" => new[] { "--allow-all-tools" },
      "gemini" => new[] { "--approval-mode=yolo" },
      "kiro" => new[] { "--trust-all-tools" },
      _ => Array.Empty<string>(),
    };
}
