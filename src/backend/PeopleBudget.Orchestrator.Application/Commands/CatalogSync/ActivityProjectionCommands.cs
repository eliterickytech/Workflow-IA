using MediatR;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Application.Interfaces.Materialization;
using PeopleBudget.Orchestrator.Domain.Aggregates.Activity;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Application.Configuration;

namespace PeopleBudget.Orchestrator.Application.Commands.CatalogSync;

/// <summary>Gates de ciclo de vida da atividade (ADR-001 secao 7).</summary>
public enum EActivityGate
{
  CodeInPr,
  ArtifactsSynced,
  RagIndexed
}

/// <summary>Snapshot da projecao de uma atividade num subprojeto.</summary>
public sealed record ActivityProjectionResult(
  string ActivityId,
  string Issue,
  Guid SubProjectId,
  string? MaterializedPath,
  bool CodeInPr,
  bool ArtifactsSynced,
  bool RagIndexed,
  DateTime? CleanedAt)
{
  public static ActivityProjectionResult From(Activity activity, Guid subProjectId)
  {
    var reference = activity.SubProjectRefs.FirstOrDefault(r => r.SubProjectId == subProjectId);
    return new ActivityProjectionResult(
      activity.Id.Value.ToString(),
      activity.Code,
      subProjectId,
      reference?.MaterializedPath,
      activity.CodeInPr,
      activity.ArtifactsSynced,
      activity.RagIndexed,
      reference?.CleanedAt);
  }
}

/// <summary>
/// Projeta o subconjunto do Mongo na raiz de um subprojeto (escopo OnActivity do
/// motor, ADR-001). EXIGE a Activity cadastrada (pela ISSUE) com o subprojeto
/// declarado no IMPACTO - projetar sem atividade e proibido; nao ha aggregate
/// paralelo criado por fora.
/// </summary>
public sealed record ProjectActivitySubsetCommand(
  Guid ProjectId,
  Guid SubProjectId,
  string SubProjectRootPath,
  string Issue,
  IReadOnlyCollection<Guid> AgentIds,
  Guid Actor) : IRequest<ActivityProjectionResult>;

public sealed class ProjectActivitySubsetCommandHandler
  : IRequestHandler<ProjectActivitySubsetCommand, ActivityProjectionResult>
{
  private readonly IActivityRepository _activities;
  private readonly ICatalogSyncService _sync;
  private readonly MaterializationOptions _options;

  public ProjectActivitySubsetCommandHandler(
    IActivityRepository activities,
    ICatalogSyncService sync,
    Microsoft.Extensions.Options.IOptions<MaterializationOptions> options)
  {
    _activities = activities;
    _sync = sync;
    _options = options.Value;
  }

  public async Task<ActivityProjectionResult> Handle(ProjectActivitySubsetCommand command, CancellationToken ct)
  {
    if (!_options.Enabled)
      throw new InvalidOperationException("Projecao por atividade desabilitada (Materialization:Enabled=false).");

    var activity = await _activities.GetByCodeAsync(command.Issue, ct)
      ?? throw new InvalidOperationException(
        $"Atividade '{command.Issue}' nao encontrada. Cadastre a atividade (POST /api/activities) antes de projetar.");

    await _sync.RunAsync(
      ECatalogSyncMode.Apply,
      command.Actor,
      new CatalogSyncScope(command.Actor, command.ProjectId)
      {
        AccessibleProjectIds = new[] { command.ProjectId }
      },
      direction: null,
      new CatalogSyncActivityContext(command.SubProjectRootPath, command.Issue, command.AgentIds),
      ct);

    activity.MarkSubProjectMaterialized(command.SubProjectId, command.SubProjectRootPath, command.Actor);
    await _activities.UpdateAsync(activity, ct);
    return ActivityProjectionResult.From(activity, command.SubProjectId);
  }
}

/// <summary>
/// Limpa a pasta projetada de um subprojeto. A remocao so ocorre se os tres gates
/// permitirem (o aggregate Activity valida): codigo no PR + artefatos sincronizados +
/// RAG indexado.
/// </summary>
public sealed record CleanActivityProjectionCommand(Guid SubProjectId, string Issue, Guid Actor)
  : IRequest<ActivityProjectionResult>;

public sealed class CleanActivityProjectionCommandHandler
  : IRequestHandler<CleanActivityProjectionCommand, ActivityProjectionResult>
{
  private readonly IActivityRepository _activities;
  private readonly IActivityWorkspaceCleaner _cleaner;

  public CleanActivityProjectionCommandHandler(IActivityRepository activities, IActivityWorkspaceCleaner cleaner)
  {
    _activities = activities;
    _cleaner = cleaner;
  }

  public async Task<ActivityProjectionResult> Handle(CleanActivityProjectionCommand command, CancellationToken ct)
  {
    var activity = await _activities.GetByCodeAsync(command.Issue, ct)
      ?? throw new InvalidOperationException($"Atividade '{command.Issue}' nao encontrada.");

    var reference = activity.SubProjectRefs.FirstOrDefault(r => r.SubProjectId == command.SubProjectId)
      ?? throw new InvalidOperationException(
        $"Subprojeto {command.SubProjectId} nao esta no IMPACTO da atividade '{command.Issue}'.");
    if (string.IsNullOrWhiteSpace(reference.MaterializedPath))
      throw new InvalidOperationException($"Atividade '{command.Issue}' nunca foi projetada neste subprojeto.");

    activity.MarkSubProjectCleaned(command.SubProjectId, command.Actor);
    _cleaner.CleanRoots(reference.MaterializedPath);
    await _activities.UpdateAsync(activity, ct);
    return ActivityProjectionResult.From(activity, command.SubProjectId);
  }
}

/// <summary>
/// Marca um gate da atividade (ADR-001 secao 7). ArtifactsSynced tambem enfileira a
/// indexacao RAG das pastas projetadas ainda nao limpas; o consumidor fecha o ciclo
/// marcando RagIndexed.
/// </summary>
public sealed record TransitionActivityGateCommand(string Issue, EActivityGate Gate, Guid Actor)
  : IRequest<ActivityProjectionResult>;

public sealed class TransitionActivityGateCommandHandler
  : IRequestHandler<TransitionActivityGateCommand, ActivityProjectionResult>
{
  private readonly IActivityRepository _activities;
  private readonly IRagIndexingQueue _ragQueue;

  public TransitionActivityGateCommandHandler(IActivityRepository activities, IRagIndexingQueue ragQueue)
  {
    _activities = activities;
    _ragQueue = ragQueue;
  }

  public async Task<ActivityProjectionResult> Handle(TransitionActivityGateCommand command, CancellationToken ct)
  {
    var activity = await _activities.GetByCodeAsync(command.Issue, ct)
      ?? throw new InvalidOperationException($"Atividade '{command.Issue}' nao encontrada.");

    switch (command.Gate)
    {
      case EActivityGate.CodeInPr:
        activity.MarkCodeInPr(command.Actor);
        break;
      case EActivityGate.ArtifactsSynced:
        activity.MarkArtifactsSynced(command.Actor);
        break;
      case EActivityGate.RagIndexed:
        activity.MarkRagIndexed(command.Actor);
        break;
      default:
        throw new ArgumentOutOfRangeException(nameof(command.Gate), command.Gate, "Gate desconhecido.");
    }

    await _activities.UpdateAsync(activity, ct);

    if (command.Gate == EActivityGate.ArtifactsSynced)
    {
      foreach (var reference in activity.SubProjectRefs)
        if (!string.IsNullOrWhiteSpace(reference.MaterializedPath) && reference.CleanedAt is null)
          await _ragQueue.EnqueueAsync(
            new RagIndexingJob(reference.SubProjectId, activity.Code, reference.MaterializedPath!, command.Actor), ct);
    }

    var subProjectId = activity.SubProjectRefs.FirstOrDefault()?.SubProjectId ?? Guid.Empty;
    return ActivityProjectionResult.From(activity, subProjectId);
  }
}
