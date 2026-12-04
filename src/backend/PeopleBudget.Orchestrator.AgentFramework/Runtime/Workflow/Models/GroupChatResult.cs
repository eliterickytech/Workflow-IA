using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;

public record GroupChatResult(
  string ConsolidatedOutput,
  int TotalTokensUsed,
  decimal TotalCostUsd,
  IReadOnlyList<GroupChatTurn> Turns)
{
  /// <summary>
  /// Verdadeiro quando todos os turnos tiveram custo informado. Basta um turno sem custo para o
  /// total da etapa ser um piso, nao o custo real.
  /// </summary>
  public bool AllCostReported => Turns.Count > 0 && Turns.All(turn => turn.CostReported);

  /// <summary>
  /// Detalhe do consumo da etapa inteira: estimado quando algum turno foi estimado (o total e em
  /// parte estimativa); a fonte junta as fontes dos turnos.
  /// </summary>
  public StepRunUsageDetail Usage
  {
    get
    {
      var sources = Turns
        .Select(turn => turn.Usage?.Source)
        .Where(source => !string.IsNullOrWhiteSpace(source))
        .Distinct()
        .ToList();
      var estimated = Turns.Count == 0 || Turns.Any(turn => turn.Usage is null || turn.Usage.Estimated);
      return new StepRunUsageDetail(
        Source: sources.Count == 0 ? StepRunUsageDetail.EstimateSource : string.Join(" + ", sources),
        Estimated: estimated);
    }
  }
}

/// <param name="CostReported">Verdadeiro quando a ferramenta informou o custo do turno.</param>
/// <param name="Usage">Fonte, quebra e marca de estimativa do turno.</param>
public record GroupChatTurn(
  string AgentName,
  string Output,
  int TokensUsed,
  decimal CostUsd,
  bool CostReported = false,
  StepRunUsageDetail? Usage = null);
