using MediatR;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.Application.Commands.CatalogSync;

/// <summary>Resultado da derivacao do gate ArtifactsSynced (RIC-178).</summary>
public sealed record ActivityArtifactsSyncResult(
  string Issue,
  bool GateMarked,
  Guid? RunId,
  int Imported,
  IReadOnlyList<string> SkippedItems,
  string? Reason);

/// <summary>
/// RIC-178 (ADR-001 secao 7): torna o gate ArtifactsSynced um fato VERIFICAVEL.
/// Roda o sync Apply na direcao FileToDb no escopo informado; se o run
/// fecha sem pendencias, marca o gate na Activity da ISSUE e enfileira
/// a indexacao RAG das pastas projetadas ainda nao limpas. Run sujo NAO marca e
/// devolve os itens pulados como motivo. Idempotente: gate ja marcado nao re-roda.
/// </summary>
public sealed record SyncActivityArtifactsCommand(string Issue, Guid Actor, CatalogSyncScope Scope)
  : IRequest<ActivityArtifactsSyncResult>;

public sealed class SyncActivityArtifactsCommandHandler
  : IRequestHandler<SyncActivityArtifactsCommand, ActivityArtifactsSyncResult>
{
  private readonly IActivityRepository _activities;
  private readonly ICatalogSyncService _sync;
  private readonly IRagIndexingQueue _ragQueue;
  private readonly ILogger<SyncActivityArtifactsCommandHandler> _logger;

  public SyncActivityArtifactsCommandHandler(
    IActivityRepository activities,
    ICatalogSyncService sync,
    IRagIndexingQueue ragQueue,
    ILogger<SyncActivityArtifactsCommandHandler> logger)
  {
    _activities = activities;
    _sync = sync;
    _ragQueue = ragQueue;
    _logger = logger;
  }

  public async Task<ActivityArtifactsSyncResult> Handle(SyncActivityArtifactsCommand cmd, CancellationToken ct)
  {
    var activity = await _activities.GetByCodeAsync(cmd.Issue, ct);
    if (activity is null)
      return new ActivityArtifactsSyncResult(cmd.Issue, false, null, 0,
        Array.Empty<string>(), $"Atividade '{cmd.Issue}' nao encontrada.");

    if (activity.ArtifactsSynced)
      return new ActivityArtifactsSyncResult(cmd.Issue, true, null, 0,
        Array.Empty<string>(), "Gate ja marcado; run dispensado.");

    CatalogSyncRunResult run;
    try
    {
      run = await _sync.RunAsync(ECatalogSyncMode.Apply, cmd.Actor, cmd.Scope, ESyncDirection.FileToDb, activity: null, ct);
    }
    catch (InvalidOperationException ex)
    {
      _logger.LogWarning(
        "ArtifactsSync [{Issue}]: run FileToDb nao executou ({Reason}); gate NAO marcado.",
        cmd.Issue, ex.Message);
      return new ActivityArtifactsSyncResult(cmd.Issue, false, null, 0, Array.Empty<string>(), ex.Message);
    }

    if (!run.RepoAvailable)
      return new ActivityArtifactsSyncResult(cmd.Issue, false, run.RunId, 0,
        Array.Empty<string>(), "Repositorio (.ai/) indisponivel; gate NAO marcado.");

    var skipped = run.Items
      .Where(i => i.Action is "skipped" or "conflict" or "failed")
      .Select(i => $"{i.Family}/{i.Key}")
      .ToList();
    var imported = run.Items.Count(i => string.Equals(i.Action, "import", StringComparison.Ordinal));

    if (skipped.Count > 0)
    {
      _logger.LogWarning(
        "ArtifactsSync [{Issue}]: run {RunId} fechou com {Count} item(ns) pulado(s) ({Items}); gate NAO marcado.",
        cmd.Issue, run.RunId, skipped.Count, string.Join(", ", skipped));
      return new ActivityArtifactsSyncResult(cmd.Issue, false, run.RunId, imported, skipped,
        "Run FileToDb fechou com itens pendentes; resolva as pendencias e rode novamente.");
    }

    activity.MarkArtifactsSynced(cmd.Actor);
    await _activities.UpdateAsync(activity, ct);

    foreach (var reference in activity.SubProjectRefs)
      if (!string.IsNullOrWhiteSpace(reference.MaterializedPath) && reference.CleanedAt is null)
        await _ragQueue.EnqueueAsync(
          new RagIndexingJob(reference.SubProjectId, activity.Code, reference.MaterializedPath!, cmd.Actor), ct);

    _logger.LogInformation(
      "ArtifactsSync [{Issue}]: run {RunId} limpo ({Imported} import(s)); gate ArtifactsSynced marcado.",
      cmd.Issue, run.RunId, imported);

    return new ActivityArtifactsSyncResult(cmd.Issue, true, run.RunId, imported, skipped, null);
  }
}
