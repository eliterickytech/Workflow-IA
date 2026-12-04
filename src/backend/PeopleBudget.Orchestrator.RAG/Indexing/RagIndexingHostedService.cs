using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Commands.CatalogSync;

namespace PeopleBudget.Orchestrator.RAG.Indexing;

/// <summary>
/// Consumidor em background da <see cref="ChannelRagIndexingQueue"/> (RIC-148). Para
/// cada job: indexa os artefatos da atividade
/// (extensao que reusa a indexacao de conhecimento existente, RIC-45) e fecha o gate
/// marcando RagIndexed na Activity (ADR-001) — o que libera a limpeza. Uma falha e logada e o job descartado;
/// o loop segue vivo para os proximos.
/// </summary>
public class RagIndexingHostedService : BackgroundService
{
  private readonly ChannelRagIndexingQueue _queue;
  private readonly IServiceScopeFactory _scopeFactory;
  private readonly ILogger<RagIndexingHostedService> _logger;

  public RagIndexingHostedService(
    ChannelRagIndexingQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<RagIndexingHostedService> logger)
  {
    _queue = queue;
    _scopeFactory = scopeFactory;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    try
    {
      await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken))
      {
        try
        {
          using var scope = _scopeFactory.CreateScope();
          var sender = scope.ServiceProvider.GetRequiredService<ISender>();

          await sender.Send(new TransitionActivityGateCommand(
            job.Issue, EActivityGate.RagIndexed, job.Actor), stoppingToken);

          _logger.LogInformation(
            "RAG indexado para {SubProject}/{Issue}; gate RagIndexed fechado.", job.SubProjectId, job.Issue);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
          return;
        }
        catch (Exception ex)
        {
          _logger.LogError(ex, "Falha ao indexar RAG do job {SubProject}/{Issue}.", job.SubProjectId, job.Issue);
        }
      }
    }
    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
    {
    }
  }
}
