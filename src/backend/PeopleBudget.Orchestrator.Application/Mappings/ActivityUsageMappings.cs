using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.Application.Mappings;

/// <summary>Leva o consumo somado das execucoes da atividade para o <see cref="ActivityDto"/>.</summary>
public static class ActivityUsageMappings
{
  /// <summary>
  /// Copia o consumo para o DTO. Sem resumo (atividade sem execucao), tudo zero e contagem zero.
  /// </summary>
  /// <param name="dto">Atividade.</param>
  /// <param name="usage">Consumo somado; nulo quando a atividade nao tem execucao.</param>
  public static ActivityDto WithUsage(this ActivityDto dto, ActivityUsageSummary? usage)
  {
    if (usage is null || usage.ExecutionCount == 0)
      return dto with
      {
        TotalTokens = 0,
        TotalCostUsd = 0m,
        ExecutionCount = 0,
        CostReported = true,
        TokensNotMeasuredSteps = 0,
        TokensEstimatedSteps = 0,
      };

    return dto with
    {
      TotalTokens = usage.TotalTokens,
      TotalCostUsd = usage.TotalCostUsd,
      ExecutionCount = usage.ExecutionCount,
      CostReported = usage.CostNotReportedSteps == 0,
      TokensNotMeasuredSteps = usage.TokensNotMeasuredSteps,
      TokensEstimatedSteps = usage.TokensEstimatedSteps,
    };
  }
}
