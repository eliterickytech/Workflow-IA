namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Detalhe do consumo de uma etapa, alem do total de tokens e do custo: de onde veio o numero,
/// se e medido, estimado ou desconhecido, e a quebra por tipo de token quando a fonte a separa.
///
/// <para>Existe para o Portal (MAF/Worker) e o harness (CLIs externas) gravarem a etapa no MESMO
/// modelo. Sem ele, um zero de "a CLI nao expoe consumo" e um zero de "a etapa nao gastou nada"
/// eram indistinguiveis, e uma estimativa por tamanho de texto aparecia como se fosse medida.</para>
/// </summary>
/// <param name="InputTokens">Entrada nao cacheada.</param>
/// <param name="OutputTokens">Saida, incluindo raciocinio.</param>
/// <param name="CacheReadTokens">Lidos do cache de prompt.</param>
/// <param name="CacheWriteTokens">Gravados no cache de prompt.</param>
/// <param name="Source">Fonte do numero (ex.: <c>codex-rollout</c>, <c>api:openai</c>, <c>estimativa</c>).</param>
/// <param name="Estimated">Tokens estimados por tamanho de texto, nao medidos.</param>
/// <param name="NotMeasured">A ferramenta nao expoe consumo: tokens desconhecidos, nao zero.</param>
public sealed record StepRunUsageDetail(
  long? InputTokens = null,
  long? OutputTokens = null,
  long? CacheReadTokens = null,
  long? CacheWriteTokens = null,
  string? Source = null,
  bool Estimated = false,
  bool NotMeasured = false)
{
  /// <summary>Consumo estimado por tamanho de texto, sem quebra.</summary>
  public static StepRunUsageDetail Estimate { get; } = new(Source: EstimateSource, Estimated: true);

  /// <summary>Nome da fonte quando o numero e uma estimativa.</summary>
  public const string EstimateSource = "estimativa";

  /// <summary>Grava o detalhe no registro da etapa.</summary>
  /// <param name="run">Registro da etapa.</param>
  internal void ApplyTo(ExecutionStepRun run)
  {
    run.InputTokens = InputTokens;
    run.OutputTokens = OutputTokens;
    run.CacheReadTokens = CacheReadTokens;
    run.CacheWriteTokens = CacheWriteTokens;
    run.UsageSource = string.IsNullOrWhiteSpace(Source) ? null : Source.Trim();
    run.TokensEstimated = Estimated && !NotMeasured;
    run.TokensNotMeasured = NotMeasured;
  }
}
