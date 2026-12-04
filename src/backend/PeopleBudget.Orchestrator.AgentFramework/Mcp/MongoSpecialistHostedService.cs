using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.MongoReview;
using PeopleBudget.Orchestrator.Application.Models.MongoReview;

namespace PeopleBudget.Orchestrator.AgentFramework.Mcp;

public sealed class MongoSpecialistHostedService(IServiceScopeFactory scopes, ILogger<MongoSpecialistHostedService> logger) : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    while (!stoppingToken.IsCancellationRequested)
    {
      try
      {
        await using var scope = scopes.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IMongoSpecialistJobs>();
        var job = await jobs.ClaimAsync(stoppingToken);
        if (job is null) { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); continue; }
        using var actor = MongoReviewActorContext.Enter(new(job.ExecutionId, job.ProjectId, job.OwnerUserId, "ExpertDeveloper"));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(20));
        try
        {
          var output = await scope.ServiceProvider.GetRequiredService<IMongoSpecialistRunner>().RunAsync(job.ExecutionId, job.Task, timeout.Token);
          await jobs.FinishAsync(job, output, null, CancellationToken.None);
        }
        catch (Exception ex)
        {
          logger.LogError(ex, "Revisao MongoDB {RequestId} da execucao {ExecutionId} interrompida", job.RequestId, job.ExecutionId);
          await jobs.FinishAsync(job, null, ex is OperationCanceledException ? "Especialista interrompido ou prazo de 20 minutos excedido." :
            ex is Domain.Exceptions.DomainException ? ex.Message : "Falha no especialista; consulte o log pelo requestId.", CancellationToken.None);
        }
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
      catch (Exception ex) { logger.LogError(ex, "Falha ao consumir a fila do especialista MongoDB"); await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
    }
  }
}
