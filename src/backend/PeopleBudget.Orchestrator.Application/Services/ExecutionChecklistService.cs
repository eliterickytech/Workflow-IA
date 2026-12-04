using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
using PeopleBudget.Orchestrator.Application.Interfaces.Integrations;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Services;

/// <summary>
/// <see cref="IExecutionChecklistService"/> sobre o repositorio do checklist, a execucao e o leitor de
/// Jira do dono da execucao (<see cref="IJiraIssueReader"/>, credencial lida do banco: o worker nao tem
/// usuario autenticado).
///
/// <para>Montagem: na primeira consulta da execucao em andamento (inicio do tracking no harness, inicio do
/// workflow no Portal, tela ou tool do agente). Os criterios vem de
/// <see cref="AcceptanceCriteriaParser"/> sobre a descricao da ISSUE; sem leitura do tracker o checklist
/// nasce com o marcador de passos e a leitura e tentada de novo (no maximo a cada
/// <see cref="CriteriaRetryInterval"/>) ate o agente registrar passos.</para>
///
/// <para>Toda alteracao grava sobre a versao lida e repete quando outra gravacao chegou antes.</para>
/// </summary>
public sealed partial class ExecutionChecklistService : IExecutionChecklistService
{
  /// <summary>Intervalo minimo entre leituras da ISSUE para completar criterios nao lidos.</summary>
  public static readonly TimeSpan CriteriaRetryInterval = TimeSpan.FromMinutes(2);

  private const int MaxAttempts = 5;
  private static readonly ConcurrentDictionary<Guid, DateTime> CriteriaAttempts = new();

  [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9]+-\d+$")]
  private static partial Regex IssueKeyRegex();

  private readonly IExecutionChecklistRepository _checklists;
  private readonly IWorkflowExecutionRepository _executions;
  private readonly IJiraIssueReader? _jira;
  private readonly ILogger<ExecutionChecklistService>? _logger;
  private readonly Interfaces.MongoReview.IMongoReviewService? _mongoReview;
  private readonly IExecutionChecklistPlanWriter? _planWriter;

  public ExecutionChecklistService(
    IExecutionChecklistRepository checklists,
    IWorkflowExecutionRepository executions,
    IJiraIssueReader? jira = null,
    ILogger<ExecutionChecklistService>? logger = null,
    Interfaces.MongoReview.IMongoReviewService? mongoReview = null,
    IExecutionChecklistPlanWriter? planWriter = null)
  {
    _checklists = checklists;
    _executions = executions;
    _jira = jira;
    _logger = logger;
    _mongoReview = mongoReview;
    _planWriter = planWriter;
  }

  public async Task<ExecutionChecklistDto?> EnsureAsync(Guid executionId, CancellationToken ct = default)
    => (await LoadAsync(executionId, create: true, ct)) is { } checklist ? await WithStagesAsync(checklist, ct) : null;

  public async Task<ExecutionChecklistDto> SetStepsAsync(
    Guid executionId, IReadOnlyList<string> steps, CancellationToken ct = default)
    => await WithStagesAsync(await MutateAsync(executionId, checklist =>
    {
      checklist.SetSteps(steps ?? [], DateTime.UtcNow);
      return true;
    }, ct), ct, synchronize: true);

  public async Task<ExecutionChecklistDto> CheckAsync(
    Guid executionId, string itemId, string evidence, string? checkedBy, CancellationToken ct = default)
    => await WithStagesAsync(await MutateAsync(executionId, checklist =>
    {
      var before = checklist.Version;
      checklist.Check(itemId, evidence, checkedBy ?? "agent", DateTime.UtcNow);
      return checklist.Version != before;
    }, ct), ct, synchronize: true);

  public async Task<ExecutionChecklistDto?> MarkSystemAsync(
    Guid executionId, EChecklistItemKind kind, string evidence, CancellationToken ct = default)
  {
    if (await LoadAsync(executionId, create: true, ct) is null) return null;
    return await WithStagesAsync(await MutateAsync(executionId, checklist => checklist.MarkSystem(kind, evidence, DateTime.UtcNow), ct), ct, synchronize: true);
  }

  public async Task EnsureCompleteAsync(Guid executionId, CancellationToken ct = default)
  {
    var checklist = await LoadAsync(executionId, create: false, ct);
    if (checklist is null)
    {
      var execution = await _executions.GetByIdAsync(executionId, ct)
        ?? throw new DomainException("Execucao nao encontrada para conferir o checklist obrigatorio.");
      if (IssueKeyRegex().IsMatch(execution.Issue?.Trim() ?? ""))
        throw new DomainException("Checklist obrigatorio indisponivel. A conclusao foi bloqueada; monte e confira o checklist da execucao.");
      return;
    }
    if (checklist.StagePolicyVersion > 0)
    {
      var dto = await WithStagesAsync(checklist, ct);
      foreach (var stage in dto.Stages ?? [])
        await EnsureStageCompleteAsync(executionId, stage.StepOrder, ct);
    }
    var pending = checklist.Items.Where(i => !(i.Kind == EChecklistItemKind.Criterion ? checklist.IsCriterionComplete(i.Id) : i.Checked) && (i.Kind != EChecklistItemKind.Criterion || checklist.IsCriterionInApprovedScope(i.Id)) && (checklist.StagePolicyVersion == 0
      || i.Kind is not (EChecklistItemKind.Step or EChecklistItemKind.AwaitingSteps))).ToList();
    if (pending.Count == 0) return;
    throw new ExecutionChecklistPendingException(PendingMessage(checklist, pending), pending.Select(i => i.Id).ToList());
  }

  /// <summary>Mensagem da recusa com cada item pendente e o que fazer.</summary>
  public static string PendingMessage(ExecutionChecklist checklist, IReadOnlyList<ExecutionChecklistItem> pending)
  {
    var lines = pending.Select(i => $"- [{i.Id}] {i.Title}{(i.IsFixed ? " (fixo)" : string.Empty)}");
    var steps = pending.Any(i => i.Kind == EChecklistItemKind.AwaitingSteps)
      ? " Registre os passos de desenvolvimento com checklist_set_steps e marque cada um."
      : string.Empty;
    return $"Checklist obrigatorio da {checklist.Issue} incompleto: {pending.Count} item(ns) pendente(s).\n"
      + string.Join("\n", lines)
      + $"\nMarque cada item com checklist_check (executionId, itemId, evidencia curta) antes de concluir.{steps}";
  }

  private async Task<ExecutionChecklist> MutateAsync(
    Guid executionId, Func<ExecutionChecklist, bool> change, CancellationToken ct)
  {
    for (var attempt = 0; attempt < MaxAttempts; attempt++)
    {
      var checklist = await LoadAsync(executionId, create: true, ct)
        ?? throw new DomainException(
          $"A execucao '{executionId}' nao tem checklist: ela nao existe, nao tem ISSUE ou ja terminou.");
      var version = checklist.Version;
      if (!change(checklist)) return checklist;
      if (await _checklists.TryReplaceAsync(checklist, version, ct)) return checklist;
    }
    throw new DomainException("O checklist foi alterado em paralelo varias vezes; tente de novo.");
  }

  private async Task<ExecutionChecklist?> LoadAsync(Guid executionId, bool create, CancellationToken ct)
  {
    var existing = await _checklists.GetByExecutionAsync(executionId, ct);
    if (existing is not null)
    {
      if (existing.CriteriaSource == EChecklistCriteriaSource.Unresolved && create)
        await TryAttachCriteriaAsync(existing, ct);
      return existing;
    }
    if (!create) return null;

    var execution = await _executions.GetByIdAsync(executionId, ct);
    var issue = execution?.Issue?.Trim();
    if (execution is null || execution.IsInTerminalState || string.IsNullOrWhiteSpace(issue) || !IssueKeyRegex().IsMatch(issue))
      return null;

    CriteriaAttempts[executionId] = DateTime.UtcNow;
    var criteria = await ReadCriteriaAsync(execution.OwnerUserId, issue, ct);
    var checklist = ExecutionChecklist.Create(executionId, execution.ActivityId, issue, criteria, DateTime.UtcNow);
    if (execution.PlannedSteps.Any(s => StageChecklistPolicy.For(s.AgentName).Count > 0))
      checklist.EnableStagePolicy();
    if (execution.PlannedSteps.Any(s => s.AgentName == "FrontendSpecialist"))
      checklist.InitializeAgentPlans(PlannedStages(execution), DateTime.UtcNow);
    if (execution.HumanHandoffsRequired && execution.PlannedSteps.Any(s => StageChecklistPolicy.IsImplementer(s.AgentName)))
      checklist.RequireAcceptanceApproval(DateTime.UtcNow);
    if (await _checklists.TryAddAsync(checklist, ct)) return checklist;
    return await _checklists.GetByExecutionAsync(executionId, ct);
  }

  private async Task TryAttachCriteriaAsync(ExecutionChecklist checklist, CancellationToken ct)
  {
    var now = DateTime.UtcNow;
    if (CriteriaAttempts.TryGetValue(checklist.Id, out var last) && now - last < CriteriaRetryInterval) return;
    CriteriaAttempts[checklist.Id] = now;

    var execution = await _executions.GetByIdAsync(checklist.Id, ct);
    if (execution is null || execution.IsInTerminalState) return;
    var criteria = await ReadCriteriaAsync(execution.OwnerUserId, checklist.Issue, ct);
    if (criteria is null) return;

    var version = checklist.Version;
    if (checklist.AttachCriteria(criteria, now))
      await _checklists.TryReplaceAsync(checklist, version, ct);
  }

  /// <summary>Criterios da ISSUE com a credencial do dono; null quando o tracker nao respondeu.</summary>
  private async Task<IReadOnlyList<string>?> ReadCriteriaAsync(string? ownerUserId, string issue, CancellationToken ct)
  {
    if (_jira is null || string.IsNullOrWhiteSpace(ownerUserId)) return null;
    try
    {
      var context = await _jira.GetIssueAsync(ownerUserId, issue, ct);
      return context is null ? null : AcceptanceCriteriaParser.Parse(context.Description);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      _logger?.LogWarning(ex, "Checklist: nao foi possivel ler a {Issue} para os criterios de aceite.", issue);
      return null;
    }
  }

  private static ExecutionChecklistDto ToDto(ExecutionChecklist checklist)
  {
    var items = checklist.Items.Select(i => new ExecutionChecklistItemDto(
      i.Id, i.Kind.ToString(), i.IsFixed, i.Title, i.Order, i.Checked, i.CheckedAt, i.CheckedBy, i.Evidence)).ToList();
    return new ExecutionChecklistDto(checklist.Id, checklist.Issue, checklist.CriteriaSource.ToString(),
      checklist.IsComplete, items.Count(i => !i.Checked), checklist.UpdatedAt, items, SnapshotVersion: checklist.Version);
  }

  public async Task<ExecutionChecklistDto> CheckStageAsync(Guid executionId, int stepOrder, Guid stepRunId,
    string itemId, string evidence, bool notApplicable, CancellationToken ct = default, bool succeeded = true)
  {
    var execution = await _executions.GetByIdAsync(executionId, ct)
      ?? throw new DomainException("Execucao nao encontrada.");
    var run = execution.StepRuns.LastOrDefault(r => r.StepOrder == stepOrder);
    if (execution.IsInTerminalState || run is null || run.Id != stepRunId || run.EndedAt is not null)
      throw new DomainException("A marcacao exige a tentativa atual e em andamento da etapa. Consulte checklist_get.");
    var actor = Models.MongoReview.MongoReviewActorContext.Current;
    if (actor is not null && (actor.ExecutionId != executionId || actor.AgentName != run.AgentName))
      throw new DomainException("O agente so pode marcar o checklist da propria etapa.");
    var current = await EnsureAsync(executionId, ct) ?? throw new DomainException("Checklist indisponivel.");
    if (itemId.StartsWith("ac-", StringComparison.Ordinal) || itemId.StartsWith("task-", StringComparison.Ordinal))
    {
      if (notApplicable) throw new DomainException("Somente mongo-review admite nao aplicavel.");
      return await WithStagesAsync(await MutateAsync(executionId, checklist =>
      {
        checklist.CheckAgentItem(stepOrder, stepRunId, run.AgentName, itemId, evidence, succeeded, DateTime.UtcNow);
        return true;
      }, ct), ct, synchronize: true);
    }
    if (!StageChecklistPolicy.For(run.AgentName).Any(i => i.Id == itemId))
      throw new DomainException("O item nao pertence ao checklist deste agente.");
    var currentChecklist = await LoadAsync(executionId, create: false, ct) ?? throw new DomainException("Checklist indisponivel.");
    currentChecklist.EnsureAcceptanceCriteriaBeforeStageItem(run.AgentName, itemId, stepOrder);
    if (succeeded && StageChecklistPolicy.IsImplementer(run.AgentName))
    {
      if (itemId == "acceptance-plan" && !current.Items.Any(i => i.Kind == "Criterion"))
        throw new DomainException("A atividade precisa de criterios de aceite registrados no refinamento antes de confirmar o planejamento.");
      if (itemId == "mongo-review")
      {
        var repository = execution.Workspace?.RepositoryPath;
        if (_mongoReview is null || string.IsNullOrWhiteSpace(repository))
          throw new DomainException("Revisao MongoDB ou repositorio indisponivel para confirmar o item.");
        var review = await _mongoReview.CheckAsync(executionId, repository, "", ct);
        if (!review.Allowed) throw new DomainException(review.Reason);
        if (review.ReviewId is null)
        {
          notApplicable = true;
          evidence = review.Reason + " " + evidence;
        }
      }
    }
    if (succeeded && run.AgentName == "ProductOwnerFinal" && itemId == "agents-complete")
    {
      foreach (var stage in current.Stages?.Where(s => s.StepOrder < stepOrder) ?? [])
        await EnsureStageCompleteAsync(executionId, stage.StepOrder, ct);
      if (execution.StepRuns.Where(r => r.StepOrder < stepOrder).GroupBy(r => r.StepOrder)
        .Any(g => g.Last().EndedAt is null || g.Last().Failed))
        throw new DomainException("Ha agente anterior em andamento ou com falha.");
    }
    return await WithStagesAsync(await MutateAsync(executionId, checklist =>
    {
      var before = checklist.Version;
      if (execution.HumanHandoffsRequired && StageChecklistPolicy.IsImplementer(run.AgentName))
        checklist.RequireAcceptanceApproval(DateTime.UtcNow);
      checklist.CheckStage(stepOrder, stepRunId, run.AgentName, itemId, evidence, notApplicable, DateTime.UtcNow, succeeded);
      if (succeeded && StageChecklistPolicy.IsImplementer(run.AgentName) && (itemId is "branch" or "pull-request" or "tracker-comment"))
        checklist.Check(itemId, evidence, "agent", DateTime.UtcNow);
      return checklist.Version != before;
    }, ct), ct, synchronize: true);
  }

  public async Task EnsureStageCompleteAsync(Guid executionId, int stepOrder, CancellationToken ct = default)
  {
    var checklist = await LoadAsync(executionId, create: true, ct);
    if (checklist is null || checklist.StagePolicyVersion == 0) return;
    var stage = (await WithStagesAsync(checklist, ct, synchronize: true)).Stages?.SingleOrDefault(s => s.StepOrder == stepOrder);
    if (stage is null) return;
    var pending = stage.Items.Where(i => !i.Checked && !i.SystemOnly).ToList();
    if (pending.Count > 0)
      throw new ExecutionChecklistPendingException($"Checklist de {stage.AgentName} incompleto: "
        + string.Join("; ", pending.Select(i => i.Title)), pending.Select(i => $"{stepOrder}/{i.Id}").ToList());
  }

  public async Task SynchronizePlanAsync(Guid executionId, CancellationToken ct = default)
  {
    if (await LoadAsync(executionId, create: true, ct) is { } checklist)
      await WithStagesAsync(checklist, ct, synchronize: true);
  }

  public async Task<ExecutionChecklistDto> ApproveAcceptanceScopeAsync(Guid executionId, int stepOrder, Guid gateId,
    Guid actor, IReadOnlyList<string>? approvedCriterionIds, CancellationToken ct = default, Guid? expectedScopeId = null)
  {
    var execution = await _executions.GetByIdAsync(executionId, ct) ?? throw new DomainException("Execucao nao encontrada.");
    var run = execution.StepRuns.LastOrDefault(r => r.StepOrder == stepOrder && StageChecklistPolicy.IsImplementer(r.AgentName));
    if (execution.Status != EExecutionStatus.AwaitingApproval || run is null)
      throw new DomainException("O escopo so pode ser aprovado no gate humano do implementador.");
    return await WithStagesAsync(await MutateAsync(executionId, checklist =>
    {
      var before = checklist.Version;
      if (expectedScopeId is not null && (checklist.CurrentAcceptanceScope(stepOrder)?.Id != expectedScopeId || checklist.CurrentAcceptanceScope(stepOrder)?.StepRunId != run.Id))
        throw new DomainException("O plano deste gate mudou. Atualize a aprovacao antes de decidir.");
      checklist.RequireAcceptanceApproval(DateTime.UtcNow);
      if (expectedScopeId is null)
        checklist.RequestAcceptanceApproval(stepOrder, run.Id, DateTime.UtcNow,
          reviseApprovedScope: checklist.CurrentAcceptanceScope(stepOrder) is { ApprovedAt: not null } prior && prior.GateId != gateId);
      var scope = checklist.CurrentAcceptanceScope(stepOrder) ?? throw new DomainException("Plano indisponivel para aprovar.");
      checklist.ApproveAcceptanceScope(scope.Id, gateId, actor, approvedCriterionIds, DateTime.UtcNow);
      return checklist.Version != before;
    }, ct), ct, synchronize: true);
  }

  private async Task<ExecutionChecklistDto> WithStagesAsync(ExecutionChecklist checklist, CancellationToken ct, bool synchronize = false)
  {
    var dto = ToDto(checklist);
    var acceptanceScope = checklist.CurrentAcceptanceScope();
    dto = dto with { Items = dto.Items.Select(i => i with {
      Checked = i.Kind == "Criterion" ? checklist.IsCriterionComplete(i.Id) : i.Checked,
      InApprovedScope = i.Kind != "Criterion" || checklist.IsCriterionInApprovedScope(i.Id) }).ToList() };
    var execution = await _executions.GetByIdAsync(checklist.ExecutionId, ct);
    if (execution is null) return dto;
    var planned = PlannedStages(execution);
    var stages = new List<StageChecklistDto>();
    foreach (var (order, agent) in planned)
    {
      if (agent == "FrontendSpecialist" && checklist.StagePolicyVersion < 2) continue;
      var plan = checklist.AgentPlans.SingleOrDefault(p => p.StepOrder == order && p.AgentName == agent);
      var stageScope = checklist.CurrentAcceptanceScope(order);
      var definitions = StageChecklistPolicy.For(agent);
      if (definitions.Count == 0) continue;
      var run = execution.StepRuns.LastOrDefault(r => r.StepOrder == order && r.AgentName == agent);
      var priorRuns = execution.StepRuns.Where(r => r.StepOrder < order).GroupBy(r => r.StepOrder).Select(g => g.Last()).ToList();
      var items = definitions.Select(definition =>
      {
        var proof = checklist.StageEvidence.LastOrDefault(e => e.StepOrder == order && e.StepRunId == run?.Id
          && e.AgentName == agent && e.ItemId == definition.Id);
        if (proof is null && stageScope?.ApprovedAt is not null && StageChecklistPolicy.IsImplementer(agent)
          && definition.Id is "branch" or "acceptance-plan"
          && execution.StepRuns.Where(r => r.StepOrder == order && r.AgentName == agent).SkipLast(1).LastOrDefault()?.Id == stageScope.StepRunId)
          proof = checklist.StageEvidence.LastOrDefault(e => e.StepRunId == stageScope.StepRunId && e.ItemId == definition.Id && e.Succeeded);
        if (proof is not null && priorRuns.Any(r => r.EndedAt is null || r.EndedAt > proof.CheckedAt
          || proof.Succeeded && r.Failed)) proof = null;
        var finalized = definition.SystemOnly && execution.Status == EExecutionStatus.Completed;
        return new StageChecklistItemDto(definition.Id, definition.Title, finalized || proof?.Succeeded == true,
          finalized ? "Execucao encerrada pelo sistema." : proof?.Evidence,
          finalized ? execution.CompletedAt : proof?.CheckedAt, proof?.NotApplicable ?? false, definition.SystemOnly,
          finalized || proof?.Succeeded == true ? "Succeeded" : proof is null ? "Pending" : "Failed");
      }).ToList();
      stages.Add(new StageChecklistDto(order, agent, run?.Id, items.Count(i => i.Checked), items,
        plan is null ? null : AgentItems(checklist, plan), plan is null ? null : ExecutionChecklist.AgentPlanPath(order, agent),
        plan?.SubProjectName ?? (plan is null ? null : Path.GetFileName(plan.RepositoryPath.TrimEnd('/', '\\'))),
        ScopeDto(stageScope), plan?.Registered ?? false));
    }
    var pending = dto.Items.Where(i => !i.Checked && i.InApprovedScope && (checklist.StagePolicyVersion == 0 || i.Kind is not ("Step" or "AwaitingSteps"))).ToList();
    var result = dto with { Stages = stages, StagePolicyVersion = checklist.StagePolicyVersion,
      PendingCount = pending.Count,
      AcceptanceScope = acceptanceScope is null ? null : new(acceptanceScope.Id, acceptanceScope.StepOrder, acceptanceScope.StepRunId,
        acceptanceScope.RequestedAt, acceptanceScope.Criteria, acceptanceScope.ApprovedCriterionIds, acceptanceScope.ApprovedBy, acceptanceScope.ApprovedAt, acceptanceScope.GateId),
      IsComplete = pending.Count == 0 && (checklist.StagePolicyVersion == 0 || stages.All(s => s.Items.All(i => i.Checked))) };
    if (synchronize && _planWriter is not null && execution.Workspace is { } workspace)
      await _planWriter.WriteAsync(workspace, result, ct);
    return result;
  }
}
