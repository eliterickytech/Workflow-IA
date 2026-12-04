using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Commands.Notifications;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Notifications;

namespace PeopleBudget.Orchestrator.API.Controllers.Monitoring;

/// <summary>
/// Sino de notificacoes do Portal Admin (RIC-96). Cada usuario ve e gerencia
/// apenas as proprias notificacoes (escopo por userId do token). A criacao e
/// server-side (gatilhos do orquestrador), por isso nao ha POST de criacao aqui.
/// </summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
  private readonly IMediator _mediator;
  public NotificationsController(IMediator mediator) => _mediator = mediator;

  private bool TryGetUserId(out Guid userId)
  {
    var raw = User.GetUserId();
    return Guid.TryParse(raw, out userId);
  }

  /// <summary>GET /api/notifications — notificacoes do usuario autenticado +
  /// total de nao lidas (badge). Filtros opcionais: projectId, unreadOnly.</summary>
  [HttpGet]
  public async Task<ActionResult<NotificationsSummaryDto>> List(
    [FromQuery] string? projectId,
    [FromQuery] bool unreadOnly = false,
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 20,
    CancellationToken ct = default)
  {
    if (!TryGetUserId(out var userId))
      return Unauthorized(new { message = "Token sem identificador de usuario valido." });

    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : null;
    var result = await _mediator.Send(
      new ListMyNotificationsQuery(userId, projectGuid, unreadOnly, page, pageSize), ct);
    return Ok(result);
  }

  /// <summary>GET /api/notifications/unread-count — contador de nao lidas do
  /// usuario (badge do sino). Reusa a query de listagem com pageSize minimo.</summary>
  [HttpGet("unread-count")]
  public async Task<ActionResult<int>> UnreadCount(
    [FromQuery] string? projectId,
    CancellationToken ct = default)
  {
    if (!TryGetUserId(out var userId))
      return Unauthorized(new { message = "Token sem identificador de usuario valido." });

    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : null;
    var result = await _mediator.Send(
      new ListMyNotificationsQuery(userId, projectGuid, UnreadOnly: false, Page: 1, PageSize: 1), ct);
    return Ok(result.UnreadCount);
  }

  /// <summary>POST /api/notifications/{id}/read — marca uma notificacao como lida.</summary>
  [HttpPost("{id}/read")]
  public async Task<IActionResult> MarkRead(string id, CancellationToken ct)
  {
    if (!TryGetUserId(out var userId))
      return Unauthorized(new { message = "Token sem identificador de usuario valido." });
    if (!Guid.TryParse(id, out var notificationId))
      return BadRequest(new { message = "Identificador de notificacao invalido." });

    var ok = await _mediator.Send(new MarkNotificationReadCommand(userId, notificationId), ct);
    return ok ? NoContent() : NotFound(new { message = "Notificacao nao encontrada." });
  }

  /// <summary>POST /api/notifications/read-all — marca todas as nao lidas do
  /// usuario como lidas (opcionalmente restritas a um projeto). Retorna a contagem.</summary>
  [HttpPost("read-all")]
  public async Task<ActionResult<int>> MarkAllRead(
    [FromQuery] string? projectId,
    CancellationToken ct = default)
  {
    if (!TryGetUserId(out var userId))
      return Unauthorized(new { message = "Token sem identificador de usuario valido." });

    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : null;
    var affected = await _mediator.Send(new MarkAllNotificationsReadCommand(userId, projectGuid), ct);
    return Ok(affected);
  }
}
