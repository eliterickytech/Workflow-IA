using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Application.Interfaces.Rag;
using PeopleBudget.Orchestrator.Application.Models.Rag;
using PeopleBudget.Orchestrator.RAG.Configuration;
using PeopleBudget.Orchestrator.Application.Configuration;
namespace PeopleBudget.Orchestrator.RAG.Indexing;

/// <summary>
/// RAG freshness poller (RIC-45): roda o reindex incremental da documentacao a cada ciclo
/// (barato — o indexador pula arquivo inalterado por fileHash).
///
/// <para>Ate a RIC-260 o ciclo tambem varria repositorios de CODIGO comparando o HEAD do git.
/// Essa parte saiu junto com a lane de codigo do RAG: o agente le o codigo pela propria CLI,
/// com grep e navegacao de simbolo, que e exato — recuperar trecho por similaridade vetorial
/// era uma aproximacao pior de capacidade que ele ja tem.</para>
/// </summary>
public class KnowledgeIndexingHostedService : BackgroundService
{
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly RagIndexingSettings _settings;
  private readonly ILogger<KnowledgeIndexingHostedService> _logger;

  public KnowledgeIndexingHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<RagIndexingSettings> settings,
    ILogger<KnowledgeIndexingHostedService> logger)
  {
    _scopeFactory = scopeFactory;
    _settings = settings.Value;
    _logger = logger;
  }

  /// <summary>
  /// Runs the poll loop while the host is alive. Exits immediately when the feature
  /// is disabled by configuration.
  /// </summary>
  /// <param name="stoppingToken">Host shutdown token.</param>
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    if (!_settings.Enabled)
    {
      _logger.LogInformation("Knowledge indexing poller disabled by configuration (KnowledgeIndexing:Enabled=false).");
      return;
    }

    var interval = TimeSpan.FromMinutes(Math.Max(1, _settings.PollIntervalMinutes));
    _logger.LogInformation(
      "Knowledge indexing poller started. Interval={IntervalMinutes}min MaxParallelRepos={MaxParallelRepos}",
      interval.TotalMinutes,
      _settings.MaxParallelRepos);

    using var timer = new PeriodicTimer(interval);
    do
    {
      try
      {
        await RunCycleAsync(stoppingToken);
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
      {
        return;
      }
      catch (Exception ex)
      {
        _logger.LogError(ex, "Knowledge indexing poll cycle failed. Next cycle keeps the schedule.");
      }
    }
    while (await WaitForNextTickSafeAsync(timer, stoppingToken));
  }

  private static async Task<bool> WaitForNextTickSafeAsync(PeriodicTimer timer, CancellationToken ct)
  {
    try
    {
      return await timer.WaitForNextTickAsync(ct);
    }
    catch (OperationCanceledException)
    {
      return false;
    }
  }

  /// <summary>
  /// Executes one poll cycle: the incremental documentation reindex (cheap — the indexer
  /// skips unchanged files by fileHash). Logs the cycle totals.
  /// </summary>
  /// <param name="ct">Cancellation token.</param>
  private async Task RunCycleAsync(CancellationToken ct)
  {
    var stopwatch = Stopwatch.StartNew();

    using var scope = _scopeFactory.CreateScope();
    var documentIndexer = scope.ServiceProvider.GetRequiredService<IRagDocumentIndexer>();
    var docsResult = await documentIndexer.IndexAsync(new DocumentKnowledgeIndexRequest(null, false), ct);

    stopwatch.Stop();
    _logger.LogInformation(
      "Knowledge indexing cycle finished. DocFilesReindexed={DocFiles} DocChunksReindexed={DocChunks} Duration={DurationMs}ms",
      docsResult.FilesIndexed,
      docsResult.ChunksIndexed,
      stopwatch.ElapsedMilliseconds);
  }
}
