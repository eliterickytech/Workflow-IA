using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.Application.Services.MongoReview;

/// <summary>
/// Regra (pura) da linha de base MongoDB exigida pelo gate de entrega do harness quando o diff
/// altera acesso ao MongoDB.
///
/// <list type="bullet">
/// <item>Sem revisao do repositorio: falta o parecer do MongoDbSpecialist.</item>
/// <item>Revisao sem chamada confirmada do especialista, pendente ou bloqueada: parecer pendente.</item>
/// <item><c>no-impact</c>: libera; o especialista registrou que o diff nao muda consulta.</item>
/// <item><c>completed</c>: cada consulta com <c>changeStatus = applied</c> precisa de captura antes,
/// captura depois e comparacao de TRABALHO comparavel (mesmo ambiente, cenario e nReturned).
/// Latencia instavel nao bloqueia: o explain e a evidencia estavel.</item>
/// </list>
/// </summary>
public static class MongoBaselineRule
{
  /// <summary>Avalia a ultima revisao do repositorio.</summary>
  /// <param name="review">Revisao mais recente, ou null.</param>
  /// <param name="captures">Capturas referenciadas pela revisao, por id.</param>
  public static MongoBaselineStatus Evaluate(MongoReviewRecord? review, IReadOnlyDictionary<Guid, MongoReadCapture> captures)
  {
    if (review is null)
      return new(MongoBaselineState.ReviewMissing, "Nenhuma revisao MongoDB registrada para o repositorio.", null, []);
    if (!review.SpecialistInvoked || !MongoReviewStatus.IsAnalyzed(review.Status))
      return new(MongoBaselineState.ReviewPending,
        review.Status == MongoReviewStatus.Blocked ? "Parecer bloqueado pelo especialista."
          : !review.SpecialistInvoked ? "Chamada do especialista nao confirmada pelo runtime."
          : "Parecer ainda pendente.", review.Id, []);
    if (review.Status == MongoReviewStatus.NoImpact)
      return new(MongoBaselineState.NoImpact, "Especialista registrou sem impacto MongoDB.", review.Id, []);

    var gaps = new List<MongoBaselineGap>();
    foreach (var query in (review.Queries ?? []).Where(q => q.ChangeStatus == "applied"))
    {
      var before = query.BeforeCaptureId is Guid b ? captures.GetValueOrDefault(b) : null;
      var after = query.AfterCaptureId is Guid a ? captures.GetValueOrDefault(a) : null;
      var scenario = before?.Scenario ?? after?.Scenario ?? query.Name;
      if (before is null)
        gaps.Add(new(query.Name, query.Collection, "before", scenario, "Sem captura de linha de base."));
      else if (after is null)
        gaps.Add(new(query.Name, query.Collection, "after", scenario, "Sem captura depois da alteracao."));
      else if (query.Comparison?.Work is not { Comparable: true })
        gaps.Add(new(query.Name, query.Collection, "comparable", scenario,
          query.Comparison?.Work?.Reason ?? "Capturas sem comparacao de trabalho (explain)."));
    }
    return gaps.Count == 0
      ? new(MongoBaselineState.Complete, "Consultas alteradas com antes e depois comparaveis.", review.Id, [])
      : new(MongoBaselineState.Incomplete, $"{gaps.Count} consulta(s) alterada(s) sem evidencia completa.", review.Id, gaps);
  }
}
