using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.EnvironmentSync;
using PeopleBudget.Orchestrator.Application.Models.EnvironmentSync;
using PeopleBudget.Orchestrator.Application.Commands.EnvironmentSync;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.API.Controllers.Sync;

/// <summary>Sincronizacao do Ambiente (RIC-197): estado e execucao POR USUARIO no
/// projeto ativo.
///
/// <para>Sincronizar NAO exige perfil: todo usuario autenticado com projeto ativo
/// sincroniza o proprio ambiente, Administrador Global inclusive. A restricao anterior
/// devolvia 403 <c>global_admin_sync_not_applicable</c> e deixava o admin sem o unico
/// processo que materializa os espelhos de skill dos harness
/// (<c>.claude/skills</c>, <c>.github/skills</c>) — correcao feita no banco descia para
/// <c>.ai/</c> pelo catalog-sync e parava ali, e o agente seguia lendo a versao velha.
/// Quem recorta o alcance e o ESCOPO (usuario + projeto ativo), nao o perfil.</para>
///
/// <para>O progresso ao vivo sai pelo <c>EnvironmentSyncHub</c>; estes endpoints cobrem
/// estado e execucao sem stream.</para></summary>
[Authorize]
[ApiController]
[Route("api/environment-sync")]
public class EnvironmentSyncController : ControllerBase
{
  private readonly IMediator _mediator;
  private readonly ICurrentUserService _currentUser;

  public EnvironmentSyncController(IMediator mediator, ICurrentUserService currentUser)
  {
    _mediator = mediator;
    _currentUser = currentUser;
  }

  [HttpGet]
  public async Task<ActionResult<SyncStateDto>> GetState(CancellationToken ct, [FromQuery] Guid? projectId = null, [FromQuery] bool includeCatalog = false)
  {
    if (Deny(out var denial)) return denial;
    var selected = await SynchronizationProjectScope.ResolveAsync(_currentUser, projectId, ct);
    return Ok(await _mediator.Send(new GetSyncStateQuery(_currentUser.UserId!.Value, selected, includeCatalog), ct));
  }

  [HttpPost]
  public Task<ActionResult<SyncStateDto>> Run(CancellationToken ct, [FromQuery] Guid? projectId = null) => RunCore(null, ct, projectId);

  [HttpPost("{key}")]
  public Task<ActionResult<SyncStateDto>> RunProcess(string key, CancellationToken ct, [FromQuery] Guid? projectId = null) => RunCore(key, ct, projectId);

  private async Task<ActionResult<SyncStateDto>> RunCore(string? key, CancellationToken ct, Guid? requestedProjectId)
  {
    if (Deny(out var denial)) return denial;
    var projectId = await SynchronizationProjectScope.ResolveAsync(_currentUser, requestedProjectId, ct);
    var userId = _currentUser.UserId!.Value;
    try
    {
      return Ok(await _mediator.Send(new RunEnvironmentSyncCommand(userId, projectId, key), ct));
    }
    catch (DomainException ex)
    {
      return BadRequest(new { message = ex.Message });
    }
  }

  private bool Deny(out ActionResult denial)
  {
    if (_currentUser.UserId is null)
    {
      denial = BadRequest(new { message = "Sessao sem usuario ou projeto ativo." });
      return true;
    }
    denial = null!;
    return false;
  }

}
