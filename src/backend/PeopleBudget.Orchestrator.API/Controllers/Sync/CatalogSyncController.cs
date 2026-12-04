using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Interfaces;
using PeopleBudget.Orchestrator.Application.Interfaces.CatalogSync;
using PeopleBudget.Orchestrator.Application.Models.CatalogSync;
using PeopleBudget.Orchestrator.Application.Commands.CatalogSync;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.CatalogSync;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Application.Services;

namespace PeopleBudget.Orchestrator.API.Controllers.Sync;

/// <summary>
/// RIC-63/RIC-176: status e execucao do sincronizador de catalogos .ai/ &lt;-&gt; DB,
/// por escopo (usuario, projeto). Partial no padrao SimulationManagementController:
/// este arquivo tem o plano completo (status/run/prune/integrity); os cortes por
/// direcao vivem em CatalogSyncController.FileToDb.cs e .DbToFile.cs.
/// GET /status verifica o conteudo sem sincronizar; POST /run|/prune exigem Administrador e
/// serializam via lock single-flight do escopo (409 se ja ha um sync ativo).
/// </summary>
[Authorize]
[ApiController]
[Route("api/catalog-sync")]
public partial class CatalogSyncController : ControllerBase
{
  private readonly IMediator _mediator;
  private readonly ICurrentUserService _currentUser;

  public CatalogSyncController(IMediator mediator, ICurrentUserService currentUser)
  {
    _mediator = mediator;
    _currentUser = currentUser;
  }

  [HttpGet("status")]
  public async Task<ActionResult<CatalogSyncStatus>> Status(CancellationToken ct, [FromQuery] Guid? projectId = null)
  {
    var scope = await GetScopeWithAccessAsync(ct, projectId);
    return Ok(await _mediator.Send(new GetCatalogSyncStatusQuery(scope), ct));
  }

  [HttpPost("run")]
  public Task<ActionResult<CatalogSyncRunResult>> Run(
    [FromBody] RunCatalogSyncRequest request,
    CancellationToken ct)
    => RunScopedAsync(ParseMode(request.Mode), direction: null, ct, request.ProjectId);

  /// <summary>POST /prune — remove os orfaos pendentes (pending-removal). Acao
  /// explicita e destrutiva: nunca acontece num Apply comum.</summary>
  [HttpPost("prune")]
  public Task<ActionResult<CatalogSyncRunResult>> Prune(CancellationToken ct, [FromQuery] Guid? projectId = null)
    => RunScopedAsync(ECatalogSyncMode.Prune, direction: null, ct, projectId);

  /// <summary>GET /integrity — relatorio somente-leitura de referencias penduradas
  /// (agente -> skill/tool/subagente inexistentes). Nao altera nada. Exige Administrador.</summary>
  [HttpGet("integrity")]
  public async Task<ActionResult<CatalogIntegrityReportDto>> Integrity(CancellationToken ct)
  {
    if (!IsAdmin())
      return Forbid();

    return Ok(await _mediator.Send(new GetCatalogIntegrityReportQuery(), ct));
  }

  /// <summary>
  /// Executa o run no escopo do usuario.
  ///
  /// <para>Sincronizar deixou de exigir Administrador: o sincronizador estava atras de um perfil
  /// que a maioria nao tem, e o efeito pratico foi alteracao feita no banco nunca descer para os
  /// arquivos. Quem restringe o alcance e o ESCOPO, nao o perfil — <see cref="GetScopeWithAccessAsync"/>
  /// limita o run aos projetos que o usuario alcanca, entao ninguem sincroniza catalogo alheio.</para>
  ///
  /// <para>Seguem restritas a Administrador as duas operacoes que NAO sao sincronizacao de rotina:
  /// <c>Seed</c> (os arquivos sobrescrevem o banco em todas as familias) e <c>Prune</c> (unica
  /// destrutiva). Liberar essas duas seria outra decisao, e nao foi tomada.</para>
  /// </summary>
  private async Task<ActionResult<CatalogSyncRunResult>> RunScopedAsync(
    ECatalogSyncMode mode,
    ESyncDirection? direction,
    CancellationToken ct, Guid? projectId = null)
  {
    if (RequiresAdmin(mode) && !IsAdmin())
      return Forbid();

    try
    {
      var scope = await GetScopeWithAccessAsync(ct, projectId);
      return Ok(await _mediator.Send(new RunCatalogSyncCommand(mode, GetActorId(), scope, direction), ct));
    }
    catch (InvalidOperationException ex)
    {
      return Conflict(new { message = ex.Message });
    }
  }

  /// <summary>Escopo do run com o recorte de acesso (RIC-191): Administrador Global
  /// sincroniza todos os produtos; admin de projeto so os produtos aos quais tem
  /// acesso — o resto nem entra no scan.</summary>
  private async Task<CatalogSyncScope> GetScopeWithAccessAsync(CancellationToken ct, Guid? projectId = null)
  {
    var selected = await SynchronizationProjectScope.ResolveAsync(_currentUser, projectId, ct);
    return new CatalogSyncScope(GetActorId(), selected) { AccessibleProjectIds = [selected] };
  }

  private static ECatalogSyncMode ParseMode(string? mode)
  {
    if (string.Equals(mode, "apply", StringComparison.OrdinalIgnoreCase))
      return ECatalogSyncMode.Apply;
    if (string.Equals(mode, "seed", StringComparison.OrdinalIgnoreCase))
      return ECatalogSyncMode.Seed;
    return ECatalogSyncMode.DryRun;
  }

  private Guid GetActorId()
    => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g)
      ? g
      : Guid.Empty;

  /// <summary>Modos que alteram o catalogo em massa e por isso seguem restritos: a carga inicial
  /// sobrescreve o banco inteiro a partir dos arquivos, e o prune remove.</summary>
  private static bool RequiresAdmin(ECatalogSyncMode mode)
    => mode is ECatalogSyncMode.Seed or ECatalogSyncMode.Prune;

  private bool IsAdmin()
    => User.IsAdmin();
}

/// <summary>Corpo do POST /run e das rotas por direcao: mode = "dry-run" (default) |
/// "apply" | "seed" (carga inicial disco -&gt; DB, RIC-191).</summary>
public record RunCatalogSyncRequest(string Mode, Guid? ProjectId = null);
