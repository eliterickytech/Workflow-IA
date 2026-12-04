using PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>Resultado da leitura: os itens so valem quando <see cref="Verified"/>.</summary>
/// <param name="Verified">A API respondeu.</param>
/// <param name="Exists">A execucao tem checklist (sem ISSUE ou anterior a regra nao tem).</param>
/// <param name="Items">Itens na ordem de exibicao.</param>
/// <param name="Problem">Motivo de nao ter verificado.</param>
public sealed record ChecklistQuery(bool Verified, bool Exists, IReadOnlyList<ChecklistItemView> Items, string? Problem)
{
  /// <summary>Leitura que nao pode ser feita.</summary>
  public static ChecklistQuery Unverified(string problem) => new(false, false, [], problem);
}

/// <summary>
/// Checklist obrigatorio da execucao pelo orquestrador (<c>/api/executions/{id}/checklist</c>), com o
/// bearer da sessao do Portal. Toda falha vira <see cref="ChecklistQuery.Unverified"/>, nunca excecao.
/// </summary>
public interface IExecutionChecklistGateway
{
  /// <summary>Le (e monta, quando falta) o checklist da execucao.</summary>
  ChecklistQuery Get(string executionId);

  /// <summary>Registra a evidencia que o gate verificou num item fixo.</summary>
  /// <param name="executionId">Execucao.</param>
  /// <param name="kind"><c>branch</c>, <c>pull-request</c> ou <c>tracker-comment</c>.</param>
  /// <param name="evidence">Evidencia verificada.</param>
  /// <returns>True quando a API aceitou.</returns>
  bool MarkSystem(string executionId, string kind, string evidence);
}
