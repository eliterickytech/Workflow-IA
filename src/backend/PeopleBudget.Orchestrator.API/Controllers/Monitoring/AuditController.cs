using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Audit;

namespace PeopleBudget.Orchestrator.API.Controllers.Monitoring;

/// <summary>
/// Endpoints de leitura do audit log.
///
/// Listagem paginada com filtros opcionais por action, actor, target,
/// e range de data. Apenas role admin.
/// </summary>
[ApiController]
[Route("api/audit-logs")]
[Authorize]
public class AuditController : ControllerBase
{
  private readonly IMediator _mediator;

  public AuditController(IMediator mediator)
  {
    _mediator = mediator;
  }

  /// <summary>
  /// Lista entradas do audit log (admin only).
  /// </summary>
  /// <param name="action">Filtrar por acao (ex.: password_changed, user_deleted)</param>
  /// <param name="actorUserId">Filtrar por quem executou</param>
  /// <param name="targetUserId">Filtrar por sobre quem foi executado</param>
  /// <param name="from">Inicio do intervalo (UTC)</param>
  /// <param name="to">Fim do intervalo (UTC)</param>
  /// <param name="page">Pagina (default 1)</param>
  /// <param name="pageSize">Tamanho da pagina (default 20, max 200)</param>
  /// <param name="projectId">Projeto (respeita o escopo do usuario)</param>
  /// <param name="issue">ISSUE de origem (ex.: RIC-282), chave exata</param>
  [HttpGet]
  public async Task<ActionResult<PagedResult<AuditLogDto>>> List(
    [FromQuery] string? action,
    [FromQuery] string? actorUserId,
    [FromQuery] string? targetUserId,
    [FromQuery] DateTime? from,
    [FromQuery] DateTime? to,
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 20,
    [FromQuery] string? projectId = null,
    [FromQuery] string? issue = null,
    CancellationToken ct = default)
  {
    if (!IsAdmin())
      return Forbid();

    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var result = await _mediator.Send(
      new ListAuditLogsQuery(action, actorUserId, targetUserId, from, to, page, pageSize, projectGuid, issue), ct);
    return Ok(result);
  }

  /// <summary>
  /// KPIs da trilha de auditoria (admin only): eventos hoje, falhas, acessos
  /// negados, acoes sensiveis e total, sobre os mesmos filtros do list.
  /// </summary>
  [HttpGet("summary")]
  public async Task<ActionResult<AuditSummaryDto>> Summary(
    [FromQuery] string? action,
    [FromQuery] string? actorUserId,
    [FromQuery] string? targetUserId,
    [FromQuery] DateTime? from,
    [FromQuery] DateTime? to,
    [FromQuery] string? projectId = null,
    CancellationToken ct = default)
  {
    if (!IsAdmin())
      return Forbid();

    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var result = await _mediator.Send(
      new GetAuditSummaryQuery(action, actorUserId, targetUserId, from, to, projectGuid), ct);
    return Ok(result);
  }

  private bool IsAdmin() => User.IsAdmin();
}
