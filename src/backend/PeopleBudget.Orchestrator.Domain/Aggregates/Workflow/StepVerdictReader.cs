using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Traduz o veredito que o agente verificador emite (campo estruturado da
/// RIC-124) para <see cref="EStepVerdict"/>.
///
/// Vocabulario de fronteira reaproveitado de <c>ExecutionGate.Verdict</c>:
/// ENTREGUE / AJUSTAR / BLOQUEADO. Valor ausente ou desconhecido cai em
/// <see cref="EStepVerdict.None"/> — o step segue como entrega normal, sem loop,
/// preservando o comportamento de quem nao tem verificador.
/// </summary>
public static class StepVerdictReader
{
  /// <summary>Nome do campo estruturado que carrega o veredito.</summary>
  public const string FieldName = "verdict";

  /// <summary>Le o veredito do dicionario de campos emitido pelo step.</summary>
  public static EStepVerdict Read(IReadOnlyDictionary<string, IReadOnlyList<string>>? fields)
  {
    if (fields is null)
      return EStepVerdict.None;

    var verdicts = fields.SelectMany(pair =>
      pair.Key.Equals(FieldName, StringComparison.OrdinalIgnoreCase) || pair.Key.Equals("parecer", StringComparison.OrdinalIgnoreCase)
        ? pair.Value.Select(Parse)
        : pair.Key.Equals("veredito", StringComparison.OrdinalIgnoreCase)
          ? pair.Value.Select(v => v.Trim().Equals("reprovado", StringComparison.OrdinalIgnoreCase) ? EStepVerdict.Blocked : Parse(v))
        : pair.Key.Equals("entrega_status", StringComparison.OrdinalIgnoreCase)
          ? pair.Value.Select(v => Parse(v) is EStepVerdict.Blocked or EStepVerdict.Adjust ? Parse(v) : EStepVerdict.None)
          : pair.Key.Equals("gates_status", StringComparison.OrdinalIgnoreCase)
            ? pair.Value.Select(v => v.Trim().Equals("vermelho", StringComparison.OrdinalIgnoreCase) ? EStepVerdict.Adjust : EStepVerdict.None)
            : Enumerable.Empty<EStepVerdict>()).ToList();
    if (verdicts.Contains(EStepVerdict.Blocked)) return EStepVerdict.Blocked;
    if (verdicts.Contains(EStepVerdict.Adjust)) return EStepVerdict.Adjust;
    return verdicts.Contains(EStepVerdict.Delivered) ? EStepVerdict.Delivered : EStepVerdict.None;
  }

  /// <summary>Traduz um unico valor textual de veredito.</summary>
  public static EStepVerdict Parse(string? value)
  {
    if (string.IsNullOrWhiteSpace(value))
      return EStepVerdict.None;

    return value.Trim().ToUpperInvariant() switch
    {
      "ENTREGUE" or "DELIVERED" or "APROVADO" or "APPROVED" => EStepVerdict.Delivered,
      "AJUSTAR" or "AJUSTES" or "ADJUST" or "REPROVADO" or "REJECTED" or "PENDENTE" or "PARCIAL" => EStepVerdict.Adjust,
      "BLOQUEADO" or "BLOCKED" or "CANCELADO" or "CANCELLED" => EStepVerdict.Blocked,
      _ => EStepVerdict.None
    };
  }

  public static string? ExternalName(EStepVerdict verdict) => verdict switch
  {
    EStepVerdict.Delivered => "ENTREGUE",
    EStepVerdict.Adjust => "AJUSTAR",
    EStepVerdict.Blocked => "BLOQUEADO",
    _ => null
  };
}
