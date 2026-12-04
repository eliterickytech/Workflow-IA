using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.Data;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;
using PeopleBudget.Orchestrator.Application.Services;
using PeopleBudget.Orchestrator.Application.Services.MongoReview;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Infrastructure.MongoReview;

public sealed class MongoReviewService(IMongoReviewStore store, IWorkflowExecutionRepository executions,
  IActivityRepository activities, ISubProjectRepository subProjects, ICurrentUserService user,
  IMongoReviewRevision revisions, IProductDatabaseEnvironments environments) : IMongoReviewService
{
  private const int DashboardLimit = 2000;

  public async Task EnsureAccessAsync(Guid executionId, CancellationToken ct) => await Authorize(executionId, ct);

  private async Task<WorkflowExecution> Authorize(Guid id, CancellationToken ct)
  {
    var execution = await executions.GetByIdAsync(id, ct) ?? throw new DomainException("Execucao nao encontrada.");
    var actor = MongoReviewActorContext.Current;
    if (actor?.ExecutionId == id && actor.ProjectId == execution.ProjectId) return execution;
    var scope = await user.GetProjectScopeAsync(null, ct);
    if (!user.IsAuthenticated || execution.ProjectId is not Guid project || !scope.Allows(project))
      throw new UnauthorizedAccessException("Execucao fora do escopo autorizado.");
    var admin = user.IsGlobalAdmin || user.IsProjectAdmin && user.ActiveProjectId == execution.ProjectId;
    if (!admin && execution.OwnerUserId != user.UserId?.ToString())
      throw new UnauthorizedAccessException("Execucao pertence a outro usuario.");
    var squads = await user.GetSquadScopeAsync(ct);
    if (squads is not null)
    {
      var activity = execution.ActivityId is Guid activityId ? await activities.GetByIdAsync(new ActivityId(activityId), ct) : null;
      if (activity?.SquadId is not Guid squad || !squads.Contains(squad))
        throw new UnauthorizedAccessException("Atividade fora da equipe autorizada.");
    }
    return execution;
  }

  public async Task RequireAsync(Guid executionId, IReadOnlyCollection<string> repositories, CancellationToken ct)
  {
    var e = await Authorize(executionId, ct);
    if (e.ProjectId is not Guid project || e.ActivityId is not Guid activityId) return;
    var existing = await store.ForExecutionAsync(executionId, ct);
    var references = repositories.Count == 0 ? e.Projects : repositories;
    var subs = (await subProjects.GetAllAsync(ct)).Where(s => s.ProjectId?.Value == project && s.IsActive
      && s.StackKey is not ("frontend" or "automation-system")
      && references.Any(r => r == MongoReviewRepository.Key(s.RepoPath, s.Name) || r == s.RepoPath || r == s.Name || r == s.DisplayName)).ToList();
    foreach (var sub in subs)
    {
      var repo = MongoReviewRepository.Key(sub.RepoPath, sub.Name);
      if (existing.Any(r => r.Repository == repo)) continue;
      if (await revisions.ScopeAsync(executionId, repo, ct) is { Required: false }) continue;
      await store.InsertAsync(new(Guid.NewGuid(), project, activityId, executionId, e.Issue ?? string.Empty,
        repo, e.OwnerUserId ?? string.Empty, DateTime.UtcNow, MongoReviewStatus.Pending), ct);
    }
  }

  public async Task<MongoReviewRecord> BeginAsync(Guid executionId, string repository, CancellationToken ct, Guid? runId = null)
  {
    var e = await Authorize(executionId, ct);
    if (e.ProjectId is not Guid project || e.ActivityId is not Guid activityId)
      throw new DomainException("Revisao exige atividade e projeto registrados.");
    var sub = (await subProjects.GetAllAsync(ct)).FirstOrDefault(s => s.ProjectId?.Value == project
      && (MongoReviewRepository.Key(s.RepoPath, s.Name) == repository || s.RepoPath == repository || s.Name == repository || s.DisplayName == repository))
      ?? throw new DomainException("Repositorio nao cadastrado no projeto da execucao.");
    repository = MongoReviewRepository.Key(sub.RepoPath, sub.Name);
    runId ??= MongoReviewActorContext.Current?.SpecialistRunId;
    if (runId is Guid invocationId)
    {
      var run = await store.GetInvocationAsync(invocationId, ct);
      if (run is null || run.ExecutionId != executionId || run.Success is not null || DateTime.UtcNow - run.StartedAt > TimeSpan.FromHours(1))
        throw new DomainException("Chamada do especialista ausente, encerrada ou expirada.");
    }
    var revision = await revisions.ReadAsync(executionId, repository, ct);
    var review = new MongoReviewRecord(Guid.NewGuid(), project, activityId, executionId,
      e.Issue ?? string.Empty, repository, e.OwnerUserId ?? string.Empty, DateTime.UtcNow,
      MongoReviewStatus.Pending, revision, SpecialistRunId: runId);
    await store.InsertAsync(review, ct);
    return review;
  }

  private async Task<MongoReviewRecord> Review(Guid id, CancellationToken ct)
  {
    var review = await store.GetAsync(id, ct) ?? throw new DomainException("Revisao nao encontrada.");
    await Authorize(review.ExecutionId, ct);
    return review;
  }

  public async Task<MongoReviewRecord> SubmitAsync(Guid reviewId, MongoReviewSubmission input, CancellationToken ct)
  {
    var review = await Review(reviewId, ct);
    if (review.Status != MongoReviewStatus.Pending || review.SpecialistInvoked)
      throw new DomainException("Crie uma nova revisao para preservar o historico.");
    if (input.Queries is null || input.Recommendation is null
      || input.Status is not (MongoReviewStatus.Completed or MongoReviewStatus.NoImpact or MongoReviewStatus.Blocked)
      || string.IsNullOrWhiteSpace(input.Summary) || input.Summary.Length > 4000
      || input.Recommendation.Length > 8000 || input.Queries.Count > 50
      || (input.Status == MongoReviewStatus.NoImpact && input.Queries.Count > 0)
      || (input.Status == MongoReviewStatus.Completed && input.Queries.Count == 0)
      || input.Queries.Select(q => q.Name).Distinct(StringComparer.Ordinal).Count() != input.Queries.Count)
      throw new DomainException("Parecer incompleto ou invalido.");
    if (review.Revision != await revisions.ReadAsync(review.ExecutionId, review.Repository, ct))
      throw new DomainException("O index Git mudou durante a revisao. Inicie outra revisao.");
    var queries = new List<MongoQueryReview>();
    foreach (var query in input.Queries)
    {
      if (query.QueryShape is null || query.QueryShape.Length > 30000 || query.Summary?.Length > 4000
        || query.Recommendation?.Length > 8000 || query.Problem?.Length > 4000 || query.Rationale?.Length > 4000)
        throw new DomainException("Consulta ou resumo invalido.");
      if (string.IsNullOrWhiteSpace(query.Name) || string.IsNullOrWhiteSpace(query.Collection))
        throw new DomainException("Identifique a consulta e a colecao.");
      if (query.ChangeStatus is not ("recommended" or "applied" or "unchanged" or "blocked"))
        throw new DomainException("Situacao da consulta deve ser recommended, applied, unchanged ou blocked.");
      if (query.ChangeStatus is "recommended" or "applied" && string.IsNullOrWhiteSpace(query.Recommendation))
        throw new DomainException($"Consulta {query.Name}: changeStatus {query.ChangeStatus} exige recommendation (o que mudar).");
      MongoReviewComparison? comparison = null;
      if (query.BeforeCaptureId.HasValue != query.AfterCaptureId.HasValue)
        comparison = new(false, "Aguardando a segunda captura.", null, null, null);
      if (query.BeforeCaptureId is Guid beforeId && query.AfterCaptureId is Guid afterId)
      {
        var before = await CaptureForReview(beforeId, review, ct);
        var after = await CaptureForReview(afterId, review, ct);
        if (before.QueryName != query.Name || before.Collection != query.Collection)
          throw new DomainException("As capturas nao correspondem a consulta declarada.");
        comparison = MongoReviewMetrics.Compare(before, after);
        if (query.ChangeStatus != "applied")
          comparison = comparison with { Comparable = false, GainPercent = null,
            Reason = "Alteracao ainda nao aplicada; as capturas nao comprovam melhoria entregue.",
            Work = comparison.Work is null ? null : comparison.Work with { Comparable = false,
              DocsReductionPercent = null, KeysReductionPercent = null,
              Reason = "Alteracao ainda nao aplicada; o explain nao comprova melhoria entregue." } };
      }
      queries.Add(query with { QueryShape = MongoQueryShape.Redact(query.QueryShape), Comparison = comparison,
        Problem = Clean(query.Problem), Rationale = Clean(query.Rationale) });
    }
    review = review with { Status = input.Status, Summary = input.Summary,
      Recommendation = input.Recommendation, Queries = queries, SpecialistInvoked = false };
    await store.ReplaceAsync(review, ct);
    return review;
  }

  /// <summary>Texto opcional sem espacos nas pontas; vazio vira null para o painel cair no fallback.</summary>
  private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

  private async Task<MongoReadCapture> CaptureForReview(Guid id, MongoReviewRecord review, CancellationToken ct)
  {
    var capture = await store.GetCaptureAsync(id, ct) ?? throw new DomainException("Captura nao encontrada.");
    var origin = await store.GetAsync(capture.ReviewId, ct);
    if (origin is null || origin.ExecutionId != review.ExecutionId || origin.ProjectId != review.ProjectId
      || origin.Repository != review.Repository) throw new DomainException("Captura fora da atividade/repositorio.");
    return capture;
  }

  public async Task<MongoReadCapture> CaptureAsync(Guid reviewId, MongoCaptureRequest input, CancellationToken ct)
  {
    var review = await Review(reviewId, ct);
    if (review.Status != MongoReviewStatus.Pending) throw new DomainException("Captura exige revisao aberta.");
    if (input.Environment != "dev") throw new DomainException("Benchmark ativo somente em DEV. Producao exige evidencia observacional separada.");
    if (input.Samples is < 7 or > 21 || input.Limit is < 1 or > 200 || string.IsNullOrWhiteSpace(input.Scenario)
      || string.IsNullOrWhiteSpace(input.QueryName)) throw new DomainException("Informe cenario, consulta e 7 a 21 amostras, com limite de 1 a 200.");
    ValidateCaptureQuery(input);
    using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
    budget.CancelAfter(TimeSpan.FromSeconds(60));
    var session = await environments.OpenAsync(review.ProjectId, input.Environment, budget.Token);
    var database = session.IsControlDatabase(input.Tenant) ? session.ControlDatabase! : session.ResolveTenant(input.Tenant).Database;
    var initialStats = await session.Reader.GetStatsAsync(input.Collection, database, budget.Token);
    var samples = new List<double>();
    string? digest = null;
    var stable = true;
    var returned = 0;
    for (var index = 0; index < input.Samples + 2; index++)
    {
      var watch = Stopwatch.StartNew();
      IReadOnlyList<string> documents;
      if (input.PipelineJson is not null)
      {
        var pipeline = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<MongoDB.Bson.BsonArray>(input.PipelineJson);
        if (pipeline.Count == 0 || pipeline[^1] is not MongoDB.Bson.BsonDocument last
          || !last.TryGetValue("$limit", out var terminalLimit) || !terminalLimit.IsNumeric || terminalLimit.ToInt64() != input.Limit)
          throw new DomainException("Benchmark de pipeline exige $limit final explicito igual ao limite do cenario (ate 200).");
        documents = (await session.Reader.AggregateAsync(input.Collection, input.PipelineJson, database, input.Limit, budget.Token)).Documents;
      }
      else documents = (await session.Reader.FindAsync(input.Collection, database,
        input.FilterJson, input.ProjectionJson, input.SortJson, input.Limit, budget.Token)).Documents;
      watch.Stop();
      IEnumerable<string> docs = string.IsNullOrWhiteSpace(input.SortJson) && input.PipelineJson is null ? documents.Order(StringComparer.Ordinal) : documents;
      var currentDigest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", docs))));
      if (digest is not null && digest != currentDigest) stable = false;
      digest = currentDigest;
      returned = documents.Count;
      if (index >= 2) samples.Add(watch.Elapsed.TotalMilliseconds);
    }
    var finalStats = await session.Reader.GetStatsAsync(input.Collection, database, budget.Token);
    var work = await ExplainWork(session.Reader, input, database, budget.Token);
    var shape = input.PipelineJson ?? System.Text.Json.JsonSerializer.Serialize(new
    {
      filter = System.Text.Json.JsonDocument.Parse(input.FilterJson ?? "{}").RootElement,
      projection = System.Text.Json.JsonDocument.Parse(input.ProjectionJson ?? "{}").RootElement,
      sort = System.Text.Json.JsonDocument.Parse(input.SortJson ?? "{}").RootElement
    });
    var capture = new MongoReadCapture(Guid.NewGuid(), review.Id, input.QueryName, session.Environment,
      database, input.Collection, input.Scenario, MongoQueryShape.Redact(shape), DateTime.UtcNow,
      samples, MongoReviewMetrics.Median(samples), digest!, returned, initialStats.DocumentCount,
      stable && initialStats.DocumentCount == finalStats.DocumentCount,
      input.PipelineJson is null ? "controlled-read" : "controlled-aggregate", input.Limit, work);
    await store.InsertCaptureAsync(capture, ct);
    return capture;
  }

  /// <summary>
  /// Explain executionStats da MESMA leitura capturada, pelo caminho do <c>product_db_explain_query</c>
  /// (<see cref="IProductDatabaseReadService.ExplainQueryAsync"/>). Falha do explain nao invalida a
  /// captura de tempo: o trabalho fica nulo e a comparacao de trabalho explica o motivo.
  /// </summary>
  private static async Task<MongoExplainWork?> ExplainWork(IProductDatabaseReadService reader,
    MongoCaptureRequest input, string database, CancellationToken ct)
  {
    try
    {
      var raw = await reader.ExplainQueryAsync(new Application.Models.Data.ProductExplainRequest(
        input.Collection, database, input.FilterJson, input.SortJson, input.ProjectionJson, input.PipelineJson,
        input.PipelineJson is null ? input.Limit : null, ExecutionStats: true), ct);
      return Tools.ExplainWorkSummary.Summarize(raw);
    }
    catch (Exception ex) when (ex is not OperationCanceledException) { return null; }
  }

  public async Task<Guid> StartSpecialistInvocationAsync(Guid executionId, CancellationToken ct)
  {
    await Authorize(executionId, ct);
    var run = new MongoSpecialistInvocation(Guid.NewGuid(), executionId, DateTime.UtcNow);
    await store.SaveInvocationAsync(run, ct);
    return run.Id;
  }

  public async Task RecordSpecialistInvocationAsync(Guid executionId, Guid runId, bool success, CancellationToken ct)
  {
    await Authorize(executionId, ct);
    var run = await store.GetInvocationAsync(runId, ct);
    if (run is null || run.ExecutionId != executionId || run.Success is not null)
      throw new DomainException("Chamada do especialista invalida.");
    await store.SaveInvocationAsync(run with { Success = success }, ct);
    foreach (var review in (await store.ForExecutionAsync(executionId, ct)).Where(r => r.SpecialistRunId == runId))
      await store.ReplaceAsync(review with { SpecialistInvoked = success,
        Status = success ? review.Status : MongoReviewStatus.Blocked }, ct);
  }

  public async Task<MongoReviewGate> CheckAsync(Guid executionId, string repository, string revision, CancellationToken ct)
  {
    var execution = await Authorize(executionId, ct);
    var subs = await subProjects.GetAllAsync(ct);
    var registered = subs.FirstOrDefault(s => s.ProjectId?.Value == execution.ProjectId
      && (MongoReviewRepository.Key(s.RepoPath, s.Name) == repository || s.RepoPath == repository || s.Name == repository));
    if (registered is not null) repository = MongoReviewRepository.Key(registered.RepoPath, registered.Name);
    if (registered is not null && await revisions.ScopeAsync(executionId, repository, ct) is { Required: false })
    {
      if (!string.IsNullOrEmpty(revision) && revision != await revisions.ReadAsync(executionId, repository, ct))
        return new(false, "O checkout/index informado diverge do repositorio inspecionado; nao e possivel dispensar a revisao MongoDB.");
      return new(true, "Revisao MongoDB nao aplicavel: o diff preparado nao altera repositorios ou acesso a dados.");
    }
    var history = await store.ForExecutionAsync(executionId, ct);
    if (!history.Any(r => r.Repository == repository) && !string.IsNullOrEmpty(revision))
    {
      var aliases = history.Where(r => r.Revision == revision).Select(r => r.Repository).Distinct().ToList();
      if (aliases.Count == 1) repository = aliases[0];
    }
    var review = history.Where(r => r.Repository == repository)
      .OrderByDescending(r => r.CreatedAt).FirstOrDefault();
    if (review is null)
    {
      var sub = subs.FirstOrDefault(s => s.ProjectId?.Value == execution.ProjectId
        && (MongoReviewRepository.Key(s.RepoPath, s.Name) == repository || s.RepoPath == repository || s.Name == repository));
      if (sub?.StackKey is "frontend" or "automation-system") return new(true, "Repositorio frontend sem entrega Backend registrada.");
      return new(false, "Backend deve chamar MongoDbSpecialist antes do commit.");
    }
    if (!review.SpecialistInvoked || !MongoReviewStatus.IsAnalyzed(review.Status))
      return new(false, "Parecer do especialista ausente, pendente ou bloqueado.", review.Id);
    var currentRevision = await revisions.ReadAsync(executionId, repository, ct);
    if (string.IsNullOrEmpty(revision)) revision = currentRevision;
    if (review.Revision != revision || revision != currentRevision)
      return new(false, "Arquivos preparados para commit mudaram apos o parecer ou o checkout diverge.", review.Id);
    return new(true, "Revisao MongoDB concluida para este index Git.", review.Id);
  }

  public async Task<MongoEfficiencyDashboard> DashboardAsync(DateTime from, DateTime to, CancellationToken ct)
  {
    if (to < from || to - from > TimeSpan.FromDays(366)) throw new DomainException("Periodo invalido (maximo 366 dias).");
    var scope = await user.GetProjectScopeAsync(user.ActiveProjectId, ct);
    var team = await TeamActivityScope.ResolveActivityIdsAsync(user, activities, ct);
    var owner = user.IsGlobalAdmin || user.IsProjectAdmin ? null : user.UserId?.ToString();
    if (scope.IsEmpty || team is { Count: 0 } || (!user.IsAuthenticated)) return new(0, 0, 0, 0, []);
    var raw = await store.ListAsync(scope, team, owner, from, to, DashboardLimit + 1, ct);
    var items = raw.Take(DashboardLimit).GroupBy(r => (r.ProjectId, r.ActivityId, r.Repository))
      .Select(g => g.OrderByDescending(r => r.CreatedAt).First()).OrderByDescending(r => r.CreatedAt).ToList();
    var measured = items.Where(r => r.SpecialistInvoked && MongoReviewStatus.IsAnalyzed(r.Status))
      .SelectMany(r => r.Queries ?? []).Select(q => q.Comparison)
      .Where(c => c?.GainPercent is not null || c?.Work?.Comparable == true).Select(c => c!).ToList();
    return new(items.Count, items.Count(r => r.SpecialistInvoked && MongoReviewStatus.IsReviewed(r.Status)),
      measured.Count, measured.Count(c => c.GainPercent < 0 || c.Work is { Comparable: true, DocsReductionPercent: < 0 }),
      items, raw.Count > DashboardLimit, measured.Count(c => c.Work?.Proven == true));
  }

  public async Task<MongoReviewDetail> DetailAsync(Guid reviewId, CancellationToken ct)
  {
    var review = await Review(reviewId, ct);
    var captures = new List<MongoReadCapture>();
    foreach (var id in (review.Queries ?? []).SelectMany(q => new[] { q.BeforeCaptureId, q.AfterCaptureId })
      .Where(id => id.HasValue).Select(id => id!.Value).Distinct())
      captures.Add(await CaptureForReview(id, review, ct));
    var history = (await store.ForExecutionAsync(review.ExecutionId, ct)).Where(r => r.Repository == review.Repository).ToList();
    return new(review, captures, history);
  }

  public async Task<MongoBaselineStatus> BaselineAsync(Guid executionId, string repository, CancellationToken ct)
  {
    var execution = await Authorize(executionId, ct);
    if (execution.ProjectId is not Guid project || execution.ActivityId is not Guid activity)
      return MongoBaselineRule.Evaluate(null, new Dictionary<Guid, MongoReadCapture>());
    var registered = (await subProjects.GetAllAsync(ct)).FirstOrDefault(s => s.ProjectId?.Value == project
      && (MongoReviewRepository.Key(s.RepoPath, s.Name) == repository || s.RepoPath == repository
        || s.Name == repository || s.DisplayName == repository));
    if (registered is not null) repository = MongoReviewRepository.Key(registered.RepoPath, registered.Name);
    var review = (await store.ForActivityAsync(project, activity, ct)).Where(r => r.Repository == repository)
      .OrderByDescending(r => r.CreatedAt).FirstOrDefault();
    var captures = new Dictionary<Guid, MongoReadCapture>();
    foreach (var id in (review?.Queries ?? []).SelectMany(q => new[] { q.BeforeCaptureId, q.AfterCaptureId }).OfType<Guid>().Distinct())
      if (await store.GetCaptureAsync(id, ct) is { } capture) captures[id] = capture;
    return MongoBaselineRule.Evaluate(review, captures);
  }

  private static void ValidateCaptureQuery(MongoCaptureRequest input)
  {
    var pipeline = input.PipelineJson ?? $"[{{\"$match\":{input.FilterJson ?? "{}"}}},{{\"$project\":{input.ProjectionJson ?? "{}"}}},{{\"$sort\":{input.SortJson ?? "{}"}}}]";
    var verdict = Tools.AggregationStageGuard.Inspect(pipeline, input.Limit);
    if (!verdict.Allowed) throw new DomainException(verdict.RejectionReason ?? "Consulta invalida.");
    if (input.PipelineJson is null) return;
    var stages = MongoDB.Bson.Serialization.BsonSerializer.Deserialize<MongoDB.Bson.BsonArray>(input.PipelineJson);
    if (stages.Count == 0 || stages[^1] is not MongoDB.Bson.BsonDocument last || last.ElementCount != 1
      || !last.TryGetValue("$limit", out var limit) || !limit.IsNumeric || limit.ToInt64() != input.Limit)
      throw new DomainException("Benchmark de pipeline exige $limit final explicito igual ao limite do cenario (ate 200).");
  }
}
