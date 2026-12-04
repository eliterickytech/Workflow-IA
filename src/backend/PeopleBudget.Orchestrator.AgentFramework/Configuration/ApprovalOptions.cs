namespace PeopleBudget.Orchestrator.AgentFramework.Configuration;

/// <summary>
/// Configuracao do gate de aprovacao (plan.md sec.12.7). O timeout do humano deve ser MENOR que o
/// deadline do adapter da CLI, que por sua vez e menor que o timeout do hook — para o adapter negar
/// (fail-closed) antes de a CLI matar o hook. Aprovacoes com latencia humana longa devem ser
/// modeladas como STEP-level (que nao segura processo de CLI), nao TOOL-level.
/// </summary>
public sealed class ApprovalOptions
{
  public const string SectionName = "Approval";

  /// <summary>Deadline do gate humano no nivel TOOL. Default 120s.</summary>
  public TimeSpan HumanGateTimeout { get; set; } = TimeSpan.FromSeconds(120);

  /// <summary>
  /// Segredo por sessao exigido no header <c>X-Approval-Token</c> dos endpoints locais. Injetado no
  /// ambiente do processo CLI no launch. Quando vazio, o guard fica aberto (apenas dev/local).
  /// </summary>
  public string? Token { get; set; }
}
