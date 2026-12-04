using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Shared.Git;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: `git checkout -b X` / `git switch -c X` e bloqueado quando X nao e a ISSUE ativa,
/// OU quando quem executa nao e o agente autorizado a criar branch.
///
/// A convencao de nome vem do ponto unico em Contracts (RIC-227, Frente 10): a mesma regra
/// que GERA o nome tambem o valida, entao o guard nao pode mais divergir do resolvedor de
/// workspace — divergencia que chegou a fazer o sistema bloquear o nome que ele proprio
/// injetava no prompt.
///
/// Os implementadores podem preparar sua propria branch com a skill do Portal. Arquiteto e
/// Devops continuam autorizados quando a preparacao lhes for atribuida.
///
/// PURA: (comando, issue, agente) -> HookDecision. Sem IO — unit-testavel direto.
/// </summary>
public static partial class BranchNameRule
{
  [GeneratedRegex(@"\bgit\s+(?:checkout\s+(?:--no-track\s+)?-b|switch\s+(?:--no-track\s+)?-c)\s+(\S+)")]
  private static partial Regex CheckoutRegex();

  /// <summary>Papeis autorizados a preparar a branch da atividade.</summary>
  public const string BranchOwnerAgent = "ExpertDeveloper, FrontendSpecialist, SystemsArchitect ou DevopsEngineer";
  private static readonly string[] BranchOwners = ["ExpertDeveloper", "FrontendSpecialist", "SystemsArchitect", "DevopsEngineer"];

  /// <summary>Fallback embutido do template block.md. Vars: {{BRANCH}}, {{ISSUE}}.</summary>
  public const string DefaultBlockTemplate =
    "[branch_name_guard] Bloqueado: branch '{{BRANCH}}' nao bate com a ISSUE ativa '{{ISSUE}}'.\n" +
    "Convencao do projeto: branch e exatamente o codigo da ISSUE (sem -dev, sem feature/).\n" +
    "Comando correto: git checkout -b {{ISSUE}}";

  /// <summary>Fallback do template de papel. Vars: {{AGENT}}, {{OWNER}}, {{ISSUE}}.</summary>
  public const string DefaultRoleBlockTemplate =
    "[branch_name_guard] Bloqueado: '{{AGENT}}' nao cria branch.\n" +
    "A preparacao pertence a {{OWNER}}, com a habilidade git-branch-setup do Portal.\n" +
    "O implementador prepara ou reutiliza a branch '{{ISSUE}}' antes de editar, sem depender de outra etapa.";

  public static HookDecision Evaluate(
    string command,
    string activeIssue,
    string? blockTemplate = null,
    string? activeAgent = null,
    string? roleBlockTemplate = null)
  {
    if (string.IsNullOrWhiteSpace(command) || string.IsNullOrWhiteSpace(activeIssue))
      return HookDecision.Allow();

    var match = CheckoutRegex().Match(command);
    if (!match.Success) return HookDecision.Allow();

    var branch = match.Groups[1].Value.Trim('\'', '"');

    if (!string.IsNullOrWhiteSpace(activeAgent) && !IsBranchOwner(activeAgent))
    {
      return HookDecision.Block(TemplateText.Substitute(
        roleBlockTemplate ?? DefaultRoleBlockTemplate,
        ("AGENT", activeAgent), ("OWNER", BranchOwnerAgent), ("ISSUE", activeIssue)));
    }

    if (WorkingBranchName.Matches(branch, activeIssue)) return HookDecision.Allow();

    return HookDecision.Block(TemplateText.Substitute(
      blockTemplate ?? DefaultBlockTemplate,
      ("BRANCH", branch), ("ISSUE", activeIssue)));
  }

  private static bool IsBranchOwner(string agent)
    => BranchOwners.Contains(agent.Trim(), StringComparer.OrdinalIgnoreCase);
}
