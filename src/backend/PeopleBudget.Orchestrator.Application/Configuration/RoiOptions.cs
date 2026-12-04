namespace PeopleBudget.Orchestrator.Application.Configuration;

/// <summary>
/// Configuracao do calculo de ROI exibido no dashboard executivo.
///
/// Formula:
///   horasEconomizadas = SUM(ManualHoursPerWorkflow[workflowName]) das execucoes Completed do periodo
///   retornoUsd        = horasEconomizadas * HourlyRateUsd
///   investidoUsd      = somatorio do TotalCostUsd (tokens) das execucoes do periodo (kpis.CostMonth)
///   ROI (%)           = (retornoUsd - investidoUsd) / investidoUsd * 100
///
/// Quando investidoUsd == 0 ou nao ha execucoes Completed, ROI = 0.
/// </summary>
public class RoiOptions
{
  public const string SectionName = "Roi";

  /// <summary>Valor/hora do dev que seria alocado para o trabalho manual (USD).</summary>
  public decimal HourlyRateUsd { get; set; } = 50m;

  /// <summary>Baseline de horas que um dev gastaria para entregar manualmente
  /// uma atividade conduzida pelo workflow {Key}. Sem entrada no dicionario
  /// -> baseline 0 (nao conta para o ROI).</summary>
  public Dictionary<string, decimal> ManualHoursPerWorkflow { get; set; } =
    new(StringComparer.OrdinalIgnoreCase)
    {
      ["basic"]      = 4m,
      ["middle"]     = 16m,
      ["sdd-simple"] = 40m,
    };
}
