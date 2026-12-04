namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Consumo somado de TODAS as execucoes de uma atividade, do Portal e do harness. Uma atividade
/// pode ter varias execucoes (retentativa, retomada, troca de workflow), e a tela so mostrava o
/// consumo de uma de cada vez.
/// </summary>
/// <param name="ActivityId">Atividade.</param>
/// <param name="ExecutionCount">Execucoes somadas.</param>
/// <param name="TotalTokens">Soma de <c>TotalTokens</c> das execucoes.</param>
/// <param name="TotalCostUsd">Soma de <c>TotalCostUsd</c> das execucoes.</param>
/// <param name="CostNotReportedSteps">Etapas cujo custo a ferramenta nao informou: o custo e um piso.</param>
/// <param name="TokensNotMeasuredSteps">Etapas cuja ferramenta nao expoe consumo.</param>
/// <param name="TokensEstimatedSteps">Etapas com tokens estimados por tamanho de texto.</param>
public sealed record ActivityUsageSummary(
  Guid ActivityId,
  int ExecutionCount,
  long TotalTokens,
  decimal TotalCostUsd,
  int CostNotReportedSteps,
  int TokensNotMeasuredSteps,
  int TokensEstimatedSteps)
{
  /// <summary>Atividade sem execucao: tudo zero, contagem zero.</summary>
  /// <param name="activityId">Atividade.</param>
  public static ActivityUsageSummary Empty(Guid activityId) => new(activityId, 0, 0, 0m, 0, 0, 0);
}
