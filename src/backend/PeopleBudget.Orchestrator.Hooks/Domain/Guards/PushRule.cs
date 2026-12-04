using System.Text.RegularExpressions;

namespace PeopleBudget.Orchestrator.Hooks.Domain.Guards;

/// <summary>
/// Regra: ultima linha de defesa do fluxo de PR (RIC-53 / H3).
/// - Bloqueia `git push` direto para develop/dev/main/master (push so via branch da ISSUE + PR).
///   `develop` so entrou na RIC-272: a regex protegia `dev`, nome que nenhuma branch deste
///   repositorio usa, e deixava aberta a branch compartilhada real.
/// - Bloqueia `git push --force`/-f em branch compartilhada.
/// - Em `az repos pr create`/`gh pr create` com --description inline: avisa (trunca
///   multilinha no Windows) e lembra o template obrigatorio de PR.
/// PURA: string -> HookDecision.
/// </summary>
public static partial class PushRule
{
  [GeneratedRegex(@"\bgit\s+push\b")]
  private static partial Regex PushRegex();

  [GeneratedRegex(@"(?:\s|:)(?:develop|dev|main|master)(?=\s|$)")]
  private static partial Regex ProtectedRegex();

  [GeneratedRegex(@"(?:--force\b|--force-with-lease\b|(?<!\w)-f(?:\s|$))")]
  private static partial Regex ForceRegex();

  [GeneratedRegex(@"\b(?:az\s+repos\s+pr\s+create|gh\s+pr\s+create)\b")]
  private static partial Regex PrCreateRegex();

  [GeneratedRegex(@"--description\s+[""']")]
  private static partial Regex InlineDescriptionRegex();

  /// <summary>Fallbacks embutidos dos templates (guardrail nunca fica mudo).</summary>
  public const string DefaultForceTemplate =
    "[push_guard] Bloqueado: push --force para branch compartilhada (develop/dev/main/master).\n" +
    "NUNCA reescreva historico de branch compartilhada.";

  public const string DefaultProtectedTemplate =
    "[push_guard] Bloqueado: `git push` direto para develop/dev/main/master.\n" +
    "Convencao: push so na branch da ISSUE + PR. Ex.: git push origin <ISSUE>.";

  public const string DefaultInlineDescriptionTemplate =
    "[push_guard] Aviso: --description inline trunca multilinha no Windows.\n" +
    "Use arquivo (--description-file / body-file) ou PATCH via API. E lembre o template\n" +
    "obrigatorio de PR (frontend/backend) definido pelo projeto ativo (.ai/{slug}/templates/).";

  public static HookDecision Evaluate(
    string command,
    string? forceTemplate = null,
    string? protectedTemplate = null,
    string? inlineDescriptionTemplate = null)
  {
    if (string.IsNullOrWhiteSpace(command)) return HookDecision.Allow();

    if (PushRegex().IsMatch(command))
    {
      var pushesProtected = ProtectedRegex().IsMatch(command);
      var isForce = ForceRegex().IsMatch(command);
      if (pushesProtected && isForce)
        return HookDecision.Block(forceTemplate ?? DefaultForceTemplate);
      if (pushesProtected)
        return HookDecision.Block(protectedTemplate ?? DefaultProtectedTemplate);
    }

    if (PrCreateRegex().IsMatch(command)
        && InlineDescriptionRegex().IsMatch(command)
        && !command.Contains("--description-file", StringComparison.Ordinal))
    {
      return HookDecision.Warn(inlineDescriptionTemplate ?? DefaultInlineDescriptionTemplate);
    }

    return HookDecision.Allow();
  }
}
