using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Access;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Access;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.API.Controllers.Access;

[ApiController]
[Route("api/access-requests")]
public class AccessRequestsController : ControllerBase
{
  private readonly IMediator _mediator;

  public AccessRequestsController(IMediator mediator) => _mediator = mediator;

  /// <summary>
  /// Solicitacao de acesso via pagina escopada pela area (`/workflow/{slug}`).
  /// Publico (AllowAnonymous). A area vem do slug (nunca do cliente). Slug invalido
  /// -> 404 generico. Duplicada / ja-membro -> 409.
  /// </summary>
  [AllowAnonymous]
  [HttpPost]
  public async Task<ActionResult<AccessRequestResult>> Create(
    [FromBody] CreateAccessRequestRequest request,
    CancellationToken ct)
  {
    try
    {
      var result = await _mediator.Send(new CreateAccessRequestCommand(request), ct);
      return StatusCode(202, result);
    }
    catch (AreaNotFoundException) { return NotFound(); }
    catch (AlreadyAreaMemberException ex) { return Conflict(new { message = ex.Message }); }
    catch (DuplicateAccessRequestException ex) { return Conflict(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  /// <summary>
  /// Fila de solicitacoes pendentes, isolada por area (CA-04). Admin Global ve
  /// todas; admin da area ve apenas a area ativa; nao-admin recebe lista vazia.
  /// </summary>
  [Authorize]
  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<AccessRequestDto>>> List(
    [FromQuery] string? status,
    CancellationToken ct)
  {
    EAccessRequestStatus? parsed = null;
    if (!string.IsNullOrWhiteSpace(status)
        && Enum.TryParse<EAccessRequestStatus>(status, ignoreCase: true, out var s))
      parsed = s;

    var result = await _mediator.Send(new ListAccessRequestsQuery(parsed), ct);
    return Ok(result);
  }

  /// <summary>Aprova a solicitacao: cria o vinculo da area e libera o acesso (CA-05).
  /// So o admin da area ativa ou o Admin Global. 403 fora da area.</summary>
  [Authorize]
  [HttpPost("{id}/approve")]
  public async Task<ActionResult<AccessRequestDto>> Approve(string id, CancellationToken ct)
  {
    try
    {
      return Ok(await _mediator.Send(new ApproveAccessRequestCommand(id), ct));
    }
    catch (AccessRequestNotFoundException) { return NotFound(); }
    catch (ProjectAccessDeniedException) { return Forbid(); }
    catch (DomainException ex) { return Conflict(new { message = ex.Message }); }
  }

  /// <summary>Recusa a solicitacao com motivo opcional e notifica o solicitante (CA-05).
  /// So o admin da area ativa ou o Admin Global. 403 fora da area.</summary>
  [Authorize]
  [HttpPost("{id}/reject")]
  public async Task<ActionResult<AccessRequestDto>> Reject(
    string id,
    [FromBody] RejectAccessRequestBody? body,
    CancellationToken ct)
  {
    try
    {
      return Ok(await _mediator.Send(new RejectAccessRequestCommand(id, body?.Reason), ct));
    }
    catch (AccessRequestNotFoundException) { return NotFound(); }
    catch (ProjectAccessDeniedException) { return Forbid(); }
    catch (DomainException ex) { return Conflict(new { message = ex.Message }); }
  }
}
