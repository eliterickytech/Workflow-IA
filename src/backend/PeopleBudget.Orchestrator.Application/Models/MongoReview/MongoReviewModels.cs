namespace PeopleBudget.Orchestrator.Application.Models.MongoReview;

public static class MongoReviewRepository
{
  public static string Key(string? repoPath, string name)
  {
    var key = string.IsNullOrWhiteSpace(repoPath) ? name : repoPath.Replace('\\', '/').TrimEnd('/').Split('/').Last();
    if (key is "." or "..") key = name;
    return key.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? key[..^4] : key;
  }
}

public static class MongoReviewStatus
{
  public const string Pending = "pending";
  public const string Completed = "completed";
  public const string NoImpact = "no-impact";
  public const string Blocked = "blocked";
  public static bool IsAnalyzed(string status) => status is Completed or NoImpact;

  /// <summary>
  /// "Analisada?" do painel: inclui a bloqueada, em que o especialista analisou e achou impedimento.
  /// O gate de entrega segue em <see cref="IsAnalyzed"/>: bloqueada nao libera commit.
  /// </summary>
  public static bool IsReviewed(string status) => IsAnalyzed(status) || status == Blocked;
}

public sealed record MongoReviewRecord(
  Guid Id, Guid ProjectId, Guid ActivityId, Guid ExecutionId, string Issue,
  string Repository, string OwnerUserId, DateTime CreatedAt, string Status,
  string? Revision = null, string? Summary = null, string? Recommendation = null,
  bool SpecialistInvoked = false, IReadOnlyList<MongoQueryReview>? Queries = null, Guid? SpecialistRunId = null)
{
  /// <summary>
  /// Coluna "Agente sugeriu mudancas?" do painel, calculada por <see cref="MongoReviewSuggestion.Evaluate"/>:
  /// null sem parecer confirmado, false sem o que melhorar e true com ao menos uma recomendacao real.
  /// </summary>
  public bool? HasSuggestion => MongoReviewSuggestion.Evaluate(this);
}

/// <summary>Parecer de uma consulta.</summary>
/// <param name="Summary">Resumo da consulta; nas revisoes antigas, sem <paramref name="Problem"/>, faz o papel do problema.</param>
/// <param name="Recommendation">O que mudar (indice, filtro, projecao, ordenacao...). Obrigatoria em recommended/applied.</param>
/// <param name="Problem">O que esta ruim, com os numeros do explain (estagio, docs examinados x retornados). Opcional.</param>
/// <param name="Rationale">Por que mudar: ganho esperado ou medido e justificativa. Opcional.</param>
public sealed record MongoQueryReview(
  string Name, string Collection, string QueryShape, string Summary,
  string Recommendation, string ChangeStatus, Guid? BeforeCaptureId = null,
  Guid? AfterCaptureId = null, MongoReviewComparison? Comparison = null,
  string? Problem = null, string? Rationale = null)
{
  /// <summary>Consulta com recomendacao real: changeStatus recommended, applied ou blocked e texto de recomendacao.</summary>
  public bool IsSuggestion => MongoReviewSuggestion.IsSuggestion(this);
}

/// <summary>
/// Regra unica de "o agente sugeriu mudancas?", usada pelo painel (DTO) para o front nao duplicar a logica.
/// <list type="bullet">
/// <item>null: revisao pendente ou sem chamada confirmada do especialista (nao analisada).</item>
/// <item>false: no-impact, ou nenhuma consulta com recomendacao (todas unchanged ou sem texto).</item>
/// <item>true: ao menos uma consulta recommended/applied/blocked com recomendacao preenchida. Vale tambem
/// para a revisao bloqueada: o especialista analisou e disse o que corrigir antes da entrega.</item>
/// </list>
/// </summary>
public static class MongoReviewSuggestion
{
  /// <summary>Consulta com recomendacao real.</summary>
  public static bool IsSuggestion(MongoQueryReview query)
    => query.ChangeStatus is "recommended" or "applied" or "blocked" && !string.IsNullOrWhiteSpace(query.Recommendation);

  /// <summary>Avalia a revisao.</summary>
  public static bool? Evaluate(MongoReviewRecord review)
  {
    if (!review.SpecialistInvoked) return null;
    if (review.Status == MongoReviewStatus.Blocked) return (review.Queries ?? []).Any(IsSuggestion) ? true : null;
    if (!MongoReviewStatus.IsAnalyzed(review.Status)) return null;
    if (review.Status == MongoReviewStatus.NoImpact) return false;
    return (review.Queries ?? []).Any(IsSuggestion);
  }
}

/// <summary>Parecer enviado por <c>mongo_review_submit</c>.</summary>
public sealed record MongoReviewSubmission(
  string Status, string Summary, string Recommendation, IReadOnlyList<MongoQueryReview> Queries);

public sealed record MongoReadCapture(
  Guid Id, Guid ReviewId, string QueryName, string Environment, string Tenant,
  string Collection, string Scenario, string QueryShape, DateTime CapturedAt,
  IReadOnlyList<double> SamplesMs, double MedianMs, string ResultDigest,
  int ReturnedCount, long CollectionCount, bool Stable, string MeasurementKind = "controlled-read", int Limit = 20,
  MongoExplainWork? Work = null);

/// <summary>
/// Trabalho do plano vencedor no explain <c>executionStats</c> da mesma consulta capturada. E a
/// metrica estavel da revisao: nao varia com cache, rede ou carga do cluster como o tempo.
/// </summary>
/// <param name="DocsExamined">totalDocsExamined.</param>
/// <param name="KeysExamined">totalKeysExamined.</param>
/// <param name="Returned">nReturned do plano.</param>
/// <param name="Stage">Estagio de leitura vencedor (COLLSCAN, IXSCAN, IDHACK...).</param>
/// <param name="IndexName">Indice usado, quando houver.</param>
public sealed record MongoExplainWork(long DocsExamined, long KeysExamined, long Returned, string Stage, string? IndexName);

public sealed record MongoCaptureRequest(
  string QueryName, string Environment, string Tenant, string Collection,
  string Scenario, string? FilterJson = null, string? ProjectionJson = null,
  string? SortJson = null, int Limit = 20, int Samples = 9, string? PipelineJson = null);

/// <summary>Comparacao antes/depois de uma consulta: latencia (DEV, instavel) e trabalho do explain (estavel).</summary>
/// <param name="Work">Reducao de documentos e chaves examinados e troca de estagio; null sem as duas capturas.</param>
/// <param name="ProductionGain">Ponto de extensao para ganho observado em producao (Datadog/APM). Sempre
/// nulo por enquanto: falta correlacionar a consulta ao span do driver MongoDB e a janela antes/depois do deploy.</param>
public sealed record MongoReviewComparison(
  bool Comparable, string Reason, double? BeforeMs, double? AfterMs,
  double? GainPercent, string MeasurementKind = "controlled-read",
  MongoWorkComparison? Work = null, MongoProductionGain? ProductionGain = null);

/// <summary>
/// Trabalho antes/depois pelo explain. Comparavel exige mesma consulta, mesmo ambiente/tenant, mesmo
/// cenario e limite e o MESMO nReturned: com resultados diferentes a reducao nao e da mesma pergunta.
/// </summary>
public sealed record MongoWorkComparison(
  bool Comparable, string Reason,
  long? DocsBefore, long? DocsAfter, double? DocsReductionPercent,
  long? KeysBefore, long? KeysAfter, double? KeysReductionPercent,
  string? StageBefore, string? StageAfter, string? IndexBefore, string? IndexAfter)
{
  /// <summary>Saiu de varredura de colecao para leitura por indice.</summary>
  public bool LeftCollectionScan => Comparable && StageBefore == "COLLSCAN" && StageAfter is not null and not "COLLSCAN";

  /// <summary>Ganho de trabalho comprovado: menos documentos examinados ou saida do COLLSCAN.</summary>
  public bool Proven => Comparable && (DocsReductionPercent > 0 || LeftCollectionScan);
}

/// <summary>Ganho medido em producao, reservado para a integracao com APM. Nao preenchido hoje.</summary>
/// <param name="Source">Origem (ex.: datadog).</param>
/// <param name="BeforeMs">p95 antes do deploy.</param>
/// <param name="AfterMs">p95 depois do deploy.</param>
/// <param name="GainPercent">Reducao percentual.</param>
public sealed record MongoProductionGain(string Source, double? BeforeMs, double? AfterMs, double? GainPercent);

public sealed record MongoReviewGate(bool Allowed, string Reason, Guid? ReviewId = null);
public sealed record MongoReviewScope(bool Required, IReadOnlyList<string> Files);
/// <param name="Measured">Consultas com comparacao confirmada de latencia ou de trabalho.</param>
/// <param name="Regressions">Consultas com latencia ou documentos examinados piores depois.</param>
/// <param name="WorkProven">Consultas com ganho de trabalho comprovado pelo explain.</param>
public sealed record MongoEfficiencyDashboard(
  int Total, int Analyzed, int Measured, int Regressions,
  IReadOnlyList<MongoReviewRecord> Items, bool Truncated = false, int WorkProven = 0);

/// <summary>Situacao da linha de base MongoDB de um repositorio, para o gate de entrega do harness.</summary>
public static class MongoBaselineState
{
  public const string ReviewMissing = "review-missing";
  public const string ReviewPending = "review-pending";
  public const string NoImpact = "no-impact";
  public const string Complete = "complete";
  public const string Incomplete = "captures-incomplete";
}

/// <summary>Linha de base de um repositorio: parecer do especialista e capturas das consultas alteradas.</summary>
/// <param name="State">Um de <see cref="MongoBaselineState"/>.</param>
/// <param name="Reason">Explicacao curta.</param>
/// <param name="ReviewId">Ultima revisao considerada.</param>
/// <param name="Queries">Consultas alteradas (changeStatus applied) com captura faltando ou nao comparavel.</param>
public sealed record MongoBaselineStatus(string State, string Reason, Guid? ReviewId, IReadOnlyList<MongoBaselineGap> Queries);

/// <summary>Consulta alterada sem evidencia completa.</summary>
/// <param name="Missing">before, after ou comparable.</param>
/// <param name="Scenario">Cenario a capturar (o da captura existente ou o nome da consulta).</param>
public sealed record MongoBaselineGap(string Name, string Collection, string Missing, string Scenario, string Reason);

public sealed record MongoReviewDetail(MongoReviewRecord Review,
  IReadOnlyList<MongoReadCapture> Captures, IReadOnlyList<MongoReviewRecord> History);

public sealed record MongoSpecialistInvocation(Guid Id, Guid ExecutionId, DateTime StartedAt, bool? Success = null);
