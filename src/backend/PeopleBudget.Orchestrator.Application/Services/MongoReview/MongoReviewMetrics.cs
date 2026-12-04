using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.Application.Services.MongoReview;

public static class MongoReviewMetrics
{
  public static double Median(IEnumerable<double> samples)
  {
    var values = samples.Order().ToArray();
    if (values.Length == 0 || values.Any(v => !double.IsFinite(v) || v < 0))
      throw new ArgumentException("Amostras de tempo invalidas.");
    var middle = values.Length / 2;
    return values.Length % 2 == 0 ? (values[middle - 1] + values[middle]) / 2 : values[middle];
  }

  /// <summary>Latencia (mediana) e trabalho (explain) antes/depois da mesma consulta.</summary>
  public static MongoReviewComparison Compare(MongoReadCapture before, MongoReadCapture after)
  {
    var work = CompareWork(before, after);
    string? reason = before.Id == after.Id ? "Use duas capturas distintas."
      : before.Environment != after.Environment || before.Tenant != after.Tenant ? "Ambiente ou tenant diferente."
      : before.Collection != after.Collection || before.QueryName != after.QueryName || before.Scenario != after.Scenario
        ? "Consulta ou cenario diferente."
      : before.Limit != after.Limit ? "Limites de retorno diferentes."
      : before.MeasurementKind != after.MeasurementKind ? "Tipos de medicao diferentes."
      : before.CapturedAt >= after.CapturedAt || after.CapturedAt - before.CapturedAt > TimeSpan.FromHours(24)
        ? "Ordem ou intervalo das capturas invalido (maximo 24 horas)."
      : !before.Stable || !after.Stable || before.SamplesMs.Count < 7 || after.SamplesMs.Count < 7
        ? "Resultado instavel ou amostra insuficiente."
      : before.CollectionCount != after.CollectionCount || before.ResultDigest != after.ResultDigest
        || before.ReturnedCount != after.ReturnedCount ? "Dados ou resultados nao equivalentes no cenario medido."
      : before.ReturnedCount == 0 ? "Cenario sem resultados; ganho nao confirmado."
      : before.MedianMs <= 0 ? "Tempo anterior sem resolucao suficiente."
      : null;
    return reason is not null
      ? new(false, reason, before.MedianMs, after.MedianMs, null, Work: work)
      : NoiseOverlaps(before, after)
      ? new(false, "Diferenca dentro da variacao observada; repetir a medicao antes de afirmar ganho.", before.MedianMs, after.MedianMs, null, Work: work)
      : new(true, "Leitura controlada; nao representa SLA da aplicacao ou ganho de producao.",
        before.MedianMs, after.MedianMs,
        Math.Round((before.MedianMs - after.MedianMs) / before.MedianMs * 100, 2), Work: work);
  }

  /// <summary>
  /// Trabalho do explain antes/depois. Comparavel = mesma consulta e colecao, mesmo ambiente e
  /// tenant, mesmo cenario e limite, ordem correta e o MESMO nReturned. Nao depende de ruido de
  /// tempo: o mesmo plano sobre os mesmos dados examina sempre as mesmas chaves e documentos.
  /// </summary>
  public static MongoWorkComparison CompareWork(MongoReadCapture before, MongoReadCapture after)
  {
    var b = before.Work;
    var a = after.Work;
    string? reason = b is null || a is null ? "Explain indisponivel em uma das capturas."
      : before.Id == after.Id ? "Use duas capturas distintas."
      : before.Environment != after.Environment || before.Tenant != after.Tenant ? "Ambiente ou tenant diferente."
      : before.Collection != after.Collection || before.QueryName != after.QueryName || before.Scenario != after.Scenario
        ? "Consulta ou cenario diferente."
      : before.Limit != after.Limit ? "Limites de retorno diferentes."
      : before.CapturedAt >= after.CapturedAt ? "A linha de base precisa ser anterior ao depois."
      : b.Returned != a.Returned ? $"nReturned diferente ({b.Returned} antes, {a.Returned} depois): nao e a mesma pergunta."
      : null;
    if (reason is not null)
      return new(false, reason, b?.DocsExamined, a?.DocsExamined, null, b?.KeysExamined, a?.KeysExamined, null,
        b?.Stage, a?.Stage, b?.IndexName, a?.IndexName);
    return new(true, "Trabalho do plano vencedor (explain executionStats) no mesmo cenario e nReturned.",
      b!.DocsExamined, a!.DocsExamined, Reduction(b.DocsExamined, a.DocsExamined),
      b.KeysExamined, a.KeysExamined, Reduction(b.KeysExamined, a.KeysExamined),
      b.Stage, a.Stage, b.IndexName, a.IndexName);
  }

  /// <summary>Reducao percentual; nula quando nao havia trabalho antes (nada a reduzir).</summary>
  private static double? Reduction(long before, long after)
    => before <= 0 ? null : Math.Round((before - after) / (double)before * 100, 2);

  private static bool NoiseOverlaps(MongoReadCapture before, MongoReadCapture after)
  {
    var difference = Math.Abs(before.MedianMs - after.MedianMs);
    if (difference == 0) return false;
    var beforeSpread = Median(before.SamplesMs.Select(value => Math.Abs(value - before.MedianMs)));
    var afterSpread = Median(after.SamplesMs.Select(value => Math.Abs(value - after.MedianMs)));
    return difference <= 2 * Math.Max(beforeSpread, afterSpread);
  }
}
