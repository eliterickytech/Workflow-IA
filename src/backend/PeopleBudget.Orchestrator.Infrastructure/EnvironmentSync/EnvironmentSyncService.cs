using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Application.Interfaces.EnvironmentSync;
using PeopleBudget.Orchestrator.Application.Models.EnvironmentSync;
using PeopleBudget.Orchestrator.Domain.Aggregates.EnvironmentSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;
using PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

namespace PeopleBudget.Orchestrator.Infrastructure.EnvironmentSync;

/// <summary>Orquestra a Sincronizacao do Ambiente (RIC-197): resolve os insumos
/// (providers liberados via <see cref="IUserLlmGrants"/>), roda os runners na ordem
/// do catalogo, publica progresso por item (contador N de M da tela) e persiste o
/// estado em <c>user_sync_control</c>. Falha de um processo NAO aborta os demais
/// (RNF-05); Running e persistido para detectar sync morto (spec secao 6).</summary>
public sealed class EnvironmentSyncService : IEnvironmentSyncService
{
  private static readonly ConcurrentDictionary<(Guid UserId, Guid ProjectId), string> ActiveRuns = new();
  private readonly CatalogReadInspection? _inspection;
  private readonly Application.Interfaces.CatalogSync.ICatalogSyncService? _catalog;
  private readonly IUserSyncControlRepository _controls;
  private readonly IUserLlmGrants _grants;
  private readonly IRepoRootResolver _repoRoot;
  private readonly IEnumerable<ISyncProcessRunner> _runners;
  private readonly Application.Interfaces.Capabilities.IUserCapabilityProfileResolver _capabilities;
  private readonly ILogger<EnvironmentSyncService> _logger;

  public EnvironmentSyncService(
    IUserSyncControlRepository controls,
    IUserLlmGrants grants,
    IRepoRootResolver repoRoot,
    IEnumerable<ISyncProcessRunner> runners,
    Application.Interfaces.Capabilities.IUserCapabilityProfileResolver capabilities,
    ILogger<EnvironmentSyncService> logger,
    CatalogReadInspection? inspection = null, Application.Interfaces.CatalogSync.ICatalogSyncService? catalog = null)
  {
    _inspection = inspection; _catalog = catalog;
    _controls = controls;
    _grants = grants;
    _repoRoot = repoRoot;
    _runners = runners;
    _capabilities = capabilities;
    _logger = logger;
  }

  public async Task<SyncStateDto> GetStateAsync(Guid userId, Guid projectId, CancellationToken ct = default, bool includeCatalog = false)
  {
    using var inspectionScopeLifetime = _inspection?.Begin();
    var control = await _controls.GetAsync(userId, projectId, ct);
    var lastSync = control?.UpdatedAt;
    if (control is null)
    {
      control = UserSyncControl.Create(userId, projectId);
    }

    control.UpsertCatalog(CatalogTuples());
    var state = ToDto(control, lastSync);
    var root = _repoRoot.Resolve();
    if (root is null) return state with { AllCompleted = false, Processes = state.Processes.Select(p => p with { Status = nameof(ESyncStatus.Pending) }).ToList() };
    var grants = await _grants.ForUserAsync(userId, projectId, ct);
    var tools = grants.Select(g => g.CliTool).Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t!).ToHashSet(StringComparer.OrdinalIgnoreCase);
    var context = new SyncContext(userId, projectId, root, tools, (_, _, _) => Task.CompletedTask)
      { CapabilityProfile = await _capabilities.ResolveAsync(userId, projectId, ct), Inspection = _inspection };
    var runners = _runners.ToDictionary(r => r.Key, StringComparer.OrdinalIgnoreCase);
    var processes = new List<SyncProcessDto>();
    foreach (var process in state.Processes)
    {
      var current = process;
      if (process.Status == nameof(ESyncStatus.Running) &&
          (!ActiveRuns.TryGetValue((userId, projectId), out var activeKey) || activeKey != process.Key))
      {
        processes.Add(process with { Status = nameof(ESyncStatus.Pending), Error = "Sincronizacao interrompida. Execute novamente para concluir este grupo." });
        continue;
      }
      if (process.Status is not (nameof(ESyncStatus.Running) or nameof(ESyncStatus.Failed))
          && runners.TryGetValue(process.Key, out var runner))
        try
        {
          if (await runner.InspectAsync(context, ct) is { } inspection)
            current = process with { Status = inspection.Status.ToString(), TargetPaths = inspection.TargetPaths, Error = inspection.Error, DriftCount = inspection.DriftCount };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
          _logger.LogWarning(ex, "Falha ao verificar grupo {Key} sem sincronizar.", process.Key);
          current = process with { Status = nameof(ESyncStatus.Pending), Error = "Nao foi possivel verificar os arquivos: " + ex.Message };
        }
      processes.Add(current);
    }
    Application.Models.CatalogSync.CatalogSyncStatus? catalog = null;
    string? catalogError = null;
    if (includeCatalog && _catalog is not null)
      try
      {
        catalog = await _catalog.GetStatusAsync(new Application.Models.CatalogSync.CatalogSyncScope(userId, projectId) {
          AccessibleProjectIds = context.AccessibleProjectIds, CapabilityProfile = context.CapabilityProfile, ReadOnly = true }, ct);
      }
      catch (Exception ex) when (ex is not OperationCanceledException)
      {
        _logger.LogWarning(ex, "Falha ao verificar catalogo na consulta unificada.");
        catalogError = "Nao foi possivel verificar o catalogo. Tente novamente.";
      }
    return state with { Processes = processes, AllCompleted = processes.All(p => p.Status is nameof(ESyncStatus.Completed) or nameof(ESyncStatus.Skipped)), Catalog = catalog, CatalogError = catalogError };
  }

  public async Task<SyncStateDto> RunAsync(
    Guid userId,
    Guid projectId,
    string? onlyKey = null,
    Func<SyncProgressEvent, Task>? onProgress = null,
    CancellationToken ct = default)
  {
    var scope = (userId, projectId);
    if (!ActiveRuns.TryAdd(scope, string.Empty))
      throw new DomainException("Ja existe uma sincronizacao em andamento para este usuario e projeto.");
    try
    {
      return await RunCoreAsync(userId, projectId, onlyKey, onProgress, ct);
    }
    finally
    {
      ActiveRuns.TryRemove(scope, out _);
    }
  }

  private async Task<SyncStateDto> RunCoreAsync(
    Guid userId, Guid projectId, string? onlyKey,
    Func<SyncProgressEvent, Task>? onProgress, CancellationToken ct)
  {
    var repoRoot = _repoRoot.Resolve()
      ?? throw new DomainException("Raiz do repositorio (.ai/) indisponivel para sincronizar o ambiente.");

    var control = await _controls.GetAsync(userId, projectId, ct)
      ?? UserSyncControl.Create(userId, projectId);
    control.UpsertCatalog(CatalogTuples());
    foreach (var interrupted in control.Processes.Where(p => p.Status == ESyncStatus.Running))
      interrupted.MarkPending();

    var grants = await _grants.ForUserAsync(userId, projectId, ct);
    var tools = grants
      .Select(g => g.CliTool)
      .Where(t => !string.IsNullOrWhiteSpace(t))
      .Select(t => t!)
      .ToHashSet(StringComparer.OrdinalIgnoreCase);

    var capabilityProfile = await _capabilities.ResolveAsync(userId, projectId, ct);

    var runnersByKey = _runners.ToDictionary(r => r.Key, StringComparer.OrdinalIgnoreCase);
    var keysToRun = EnvironmentSyncCatalog.Definitions
      .Select(d => d.Key)
      .Where(k => onlyKey is null || string.Equals(k, onlyKey, StringComparison.OrdinalIgnoreCase))
      .ToList();
    if (keysToRun.Count == 0)
      throw new DomainException($"Processo de sincronizacao desconhecido: '{onlyKey}'.");

    foreach (var key in keysToRun)
    {
      ct.ThrowIfCancellationRequested();
      var process = control.GetProcess(key)!;

      if (!runnersByKey.TryGetValue(key, out var runner))
      {
        process.MarkFailed($"Runner do processo '{key}' nao registrado.");
        continue;
      }

      var completedFiles = 0;
      var totalFiles = 0;
      var context = new SyncContext(
        userId, projectId, repoRoot, tools,
        (index, total, item) =>
        {
          completedFiles = index;
          totalFiles = total;
          return Emit(onProgress, key, ESyncStatus.Running, index, total, item, null);
        })
      {
        CapabilityProfile = capabilityProfile
      };

      var previousTargets = process.TargetPaths?.ToList() ?? new List<string>();

      try
      {
        ActiveRuns[(userId, projectId)] = key;
        process.MarkRunning();
        await _controls.SaveAsync(control, ct);
        await Emit(onProgress, key, ESyncStatus.Running, 0, 0, null, null);
        var outcome = await runner.RunAsync(context, ct);
        if (outcome.Status == ESyncStatus.Completed)
          RemoveOrphanTargets(repoRoot, previousTargets, outcome.TargetPaths, key);
        Apply(process, outcome);
        await Emit(onProgress, key, outcome.Status,
          totalFiles > 0 ? completedFiles : outcome.TargetPaths.Count,
          totalFiles > 0 ? totalFiles : outcome.TargetPaths.Count, null, outcome.Error);
      }
      catch (OperationCanceledException)
      {
        process.MarkPending();
        using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
          await _controls.SaveAsync(control, cleanup.Token);
        }
        catch (Exception ex)
        {
          _logger.LogWarning(ex, "Nao foi possivel salvar o cancelamento da sincronizacao {Key}.", key);
        }
        throw;
      }
      catch (Exception ex)
      {
        _logger.LogError(ex, "EnvironmentSync: processo {Key} falhou para {UserId}/{ProjectId}.", key, userId, projectId);
        process.MarkFailed(ex.Message);
        await Emit(onProgress, key, ESyncStatus.Failed, completedFiles, totalFiles, null, ex.Message);
      }

      await _controls.SaveAsync(control, ct);
    }

    control.Touch();
    await _controls.SaveAsync(control, ct);
    return ToDto(control, control.UpdatedAt);
  }

  /// <summary>Reconciliacao (RIC-201): remove do workspace os alvos que ESTE
  /// processo escreveu na execucao anterior e que deixaram de ser aplicaveis ao
  /// perfil atual — e o que faz a troca de provider limpar o material antigo.
  /// Nunca remove caminho que o processo nao registrou, e nunca sai da raiz do
  /// repositorio. Pasta que fica vazia apos a remocao tambem e apagada, para nao
  /// deixar esqueleto de skill no harness.</summary>
  private void RemoveOrphanTargets(
    string repoRoot,
    IReadOnlyCollection<string> previousTargets,
    IReadOnlyCollection<string> currentTargets,
    string processKey)
  {
    var current = currentTargets.ToHashSet(StringComparer.OrdinalIgnoreCase);
    var orphans = previousTargets.Where(path => !current.Contains(path)).ToList();
    if (orphans.Count == 0)
      return;

    var rootFullPath = Path.GetFullPath(repoRoot);
    var removed = 0;

    foreach (var relative in orphans)
    {
      try
      {
        var absolute = Path.GetFullPath(
          Path.Combine(repoRoot, relative.Replace('/', Path.DirectorySeparatorChar)));

        if (!absolute.StartsWith(rootFullPath, StringComparison.OrdinalIgnoreCase))
          continue;

        if (!File.Exists(absolute))
          continue;

        File.Delete(absolute);
        removed++;
        RemoveEmptyDirectory(Path.GetDirectoryName(absolute), rootFullPath);
      }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
      {
        _logger.LogWarning(ex,
          "EnvironmentSync: falha ao remover alvo orfao '{Target}' do processo {Key}.", relative, processKey);
      }
    }

    if (removed > 0)
      _logger.LogDebug(
        "EnvironmentSync: {Removed} alvo(s) orfao(s) removido(s) do processo {Key}.", removed, processKey);
  }

  private static void RemoveEmptyDirectory(string? directory, string rootFullPath)
  {
    if (string.IsNullOrWhiteSpace(directory))
      return;

    var fullPath = Path.GetFullPath(directory);
    if (!fullPath.StartsWith(rootFullPath, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(fullPath, rootFullPath, StringComparison.OrdinalIgnoreCase))
      return;

    if (Directory.Exists(fullPath) && !Directory.EnumerateFileSystemEntries(fullPath).Any())
      Directory.Delete(fullPath);
  }

  private static void Apply(SyncProcess process, SyncProcessOutcome outcome)
  {
    switch (outcome.Status)
    {
      case ESyncStatus.Completed:
        process.MarkCompleted(outcome.ContentHash, outcome.TargetPaths);
        break;
      case ESyncStatus.Skipped:
        process.MarkSkipped(outcome.Error);
        break;
      case ESyncStatus.Failed:
        process.MarkFailed(outcome.Error ?? "Falha desconhecida.", outcome.TargetPaths);
        break;
      default:
        process.MarkPending();
        break;
    }
  }

  private static Task Emit(
    Func<SyncProgressEvent, Task>? onProgress,
    string key, ESyncStatus status, int index, int total, string? currentItem, string? error)
    => onProgress is null
      ? Task.CompletedTask
      : onProgress(new SyncProgressEvent(key, status.ToString(), index, total, currentItem, error));

  private static IEnumerable<(string, string, string, string)> CatalogTuples()
    => EnvironmentSyncCatalog.Definitions.Select(d => (d.Key, d.DisplayName, d.Description, d.ToolTip));

  private static SyncStateDto ToDto(UserSyncControl control, DateTime? persistedAt)
    => new(
      control.ProjectId.ToString(),
      persistedAt,
      control.AllSettledWithoutFailure(),
      control.Processes
        .Select(p => new SyncProcessDto(
          p.Key, p.DisplayName, p.ToolTip, p.Status.ToString(),
          p.ContentHash, p.TargetPaths, p.Error, p.UpdatedAt))
        .ToList());
}
