using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;

namespace PeopleBudget.Orchestrator.Infrastructure.DbScripts;

/// <summary>
/// Consome a fila de execucoes de script, uma por vez: extracoes grandes disputam o mesmo
/// cluster do produto, e duas em paralelo so deixariam as duas lentas.
///
/// <para>Ao subir, fecha como falha o que ficou em fila ou rodando no processo anterior. Retomar
/// as cegas uma escrita interrompida e justamente o que o dry-run existe para evitar.</para>
/// </summary>
public sealed class DbScriptRunnerHostedService(
  IDbScriptRunQueue queue,
  IServiceScopeFactory scopes,
  ILogger<DbScriptRunnerHostedService> logger) : BackgroundService
{
  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    await CloseInterruptedAsync(stoppingToken);

    while (!stoppingToken.IsCancellationRequested)
    {
      Guid runId;
      try
      {
        runId = await queue.DequeueAsync(stoppingToken);
      }
      catch (OperationCanceledException)
      {
        break;
      }

      var token = queue.Register(runId, stoppingToken);
      try
      {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IDbScriptExecutor>().ExecuteAsync(runId, token);
      }
      catch (Exception ex)
      {
        logger.LogError(ex, "Execucao de script {RunId} terminou com erro nao tratado", runId);
      }
      finally
      {
        queue.Complete(runId);
      }
    }
  }

  private async Task CloseInterruptedAsync(CancellationToken ct)
  {
    try
    {
      using var scope = scopes.CreateScope();
      var store = scope.ServiceProvider.GetRequiredService<IDbScriptStore>();
      var notifier = scope.ServiceProvider.GetRequiredService<IDbScriptRunNotifier>();
      foreach (var run in await store.ListUnfinishedRunsAsync(DbScriptRunQueue.HostName, ct))
      {
        var closed = run with
        {
          Status = DbScriptRunStatuses.Failed,
          FinishedAt = DateTime.UtcNow,
          Error = "Interrompida: o servico reiniciou durante a execucao. Rode de novo (escrita exige novo dry-run).",
        };
        await store.ReplaceRunAsync(closed, ct);
        await notifier.RunChangedAsync(closed, ct);
      }
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
      logger.LogWarning(ex, "Nao foi possivel fechar as execucoes de script interrompidas");
    }
  }
}
