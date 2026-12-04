using Microsoft.AspNetCore.SignalR;
using PeopleBudget.Orchestrator.Application.Interfaces.DbScripts;
using PeopleBudget.Orchestrator.Application.Models.DbScripts;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Andamento das execucoes de script no <see cref="OrchestratorHub"/> (evento
/// <c>DbScriptRunChanged</c>): e o que move a barra de progresso da tela. Vai so o resumo, sem os
/// parametros. Execucao enfileirada pelo Worker nao passa por aqui; a tela a encontra pela
/// consulta periodica.
/// </summary>
public sealed class SignalRDbScriptRunNotifier(IHubContext<OrchestratorHub> hub) : IDbScriptRunNotifier
{
  public const string EventName = "DbScriptRunChanged";

  public Task RunChangedAsync(DbScriptRun run, CancellationToken ct = default)
    => hub.Clients.All.SendAsync(EventName, new
    {
      id = run.Id,
      projectId = run.ProjectId,
      scriptId = run.ScriptId,
      status = run.Status,
      percent = run.Progress.Percent,
      processed = run.Progress.Processed,
      total = run.Progress.Total,
      error = run.Error,
    }, ct);
}
