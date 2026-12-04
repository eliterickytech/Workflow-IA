using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.CatalogSync;

namespace PeopleBudget.Orchestrator.API.Controllers.Sync;

/// <summary>
/// RIC-178: derivacao do gate ArtifactsSynced. Dispara o run FileToDb no escopo do
/// usuario autenticado e marca o gate na Activity da ISSUE apenas se o run fechar
/// limpo. Aberto a qualquer usuario autenticado (e o fim do fluxo da PROPRIA
/// atividade, nao administracao do catalogo): importa somente familias FileToDb e
/// nunca projeta nem remove nada.
/// </summary>
public partial class CatalogSyncController
{
  [HttpPost("activities/{issue}/artifacts")]
  public async Task<ActionResult<ActivityArtifactsSyncResult>> SyncActivityArtifacts(
    string issue,
    CancellationToken ct)
  {
    if (string.IsNullOrWhiteSpace(issue))
      return BadRequest(new { message = "Informe a ISSUE." });

    try
    {
      return Ok(await _mediator.Send(
        new SyncActivityArtifactsCommand(issue.Trim(), GetActorId(), await GetScopeWithAccessAsync(ct)), ct));
    }
    catch (InvalidOperationException ex)
    {
      return Conflict(new { message = ex.Message });
    }
  }
}
