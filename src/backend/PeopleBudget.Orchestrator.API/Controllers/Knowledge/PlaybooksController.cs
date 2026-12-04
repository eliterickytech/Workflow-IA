using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Playbooks;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Playbooks;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Web.Extensions;

namespace PeopleBudget.Orchestrator.API.Controllers.Knowledge;

/// <summary>
/// Cadastro curado de playbooks do projeto (Memoria &gt; Playbooks). Leitura para quem tem a
/// area; escrita para Administrador do projeto ou Global. O projeto de um item novo e o ATIVO
/// da sessao; o escopo de leitura padrao tambem, e <c>projectId</c> na query restringe, nunca
/// amplia. DELETE arquiva; o PUT com <c>isActive=true</c> reativa.
/// </summary>
[Authorize]
[ApiController]
[Route("api/playbooks")]
public class PlaybooksController : ControllerBase
{
  private const string NotFoundMessage = "Playbook nao encontrado.";

  private readonly IMediator _mediator;

  public PlaybooksController(IMediator mediator) => _mediator = mediator;

  /// <summary>GET /api/playbooks — playbooks do projeto, do mais recente para o mais antigo.</summary>
  /// <param name="isActive">Ativos/arquivados; vazio = todos.</param>
  /// <param name="projectId">Projeto pedido; vazio = projeto ativo da sessao.</param>
  /// <param name="ct">Token de cancelamento.</param>
  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<PlaybookDto>>> List(
    [FromQuery] bool? isActive = null, [FromQuery] string? projectId = null, CancellationToken ct = default)
    => Ok(await _mediator.Send(new ListPlaybooksQuery(ResolveProjectId(projectId), isActive), ct));

  /// <summary>GET /api/playbooks/{id}</summary>
  [HttpGet("{id:guid}")]
  public async Task<ActionResult<PlaybookDto>> GetById(
    Guid id, [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    var dto = await _mediator.Send(new GetPlaybookByIdQuery(id, ResolveProjectId(projectId)), ct);
    return dto is null ? NotFound(new { message = NotFoundMessage }) : Ok(dto);
  }

  /// <summary>POST /api/playbooks — cria no projeto ativo da sessao.</summary>
  [HttpPost]
  public async Task<ActionResult<PlaybookDto>> Create([FromBody] CreatePlaybookRequest request, CancellationToken ct)
  {
    if (!CanWrite()) return Forbid();
    if (!Guid.TryParse(User.GetProjectId(), out var projectId))
      return BadRequest(new { message = "Selecione um projeto ativo antes de cadastrar." });

    try
    {
      var dto = await _mediator.Send(new CreatePlaybookCommand(projectId, request, GetActorId()), ct);
      return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }
    catch (SharedCatalogForbiddenException) { return Forbid(); }
    catch (DomainException ex) { return Conflict(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  /// <summary>PUT /api/playbooks/{id} — edita; <c>isActive</c> arquiva ou reativa.</summary>
  [HttpPut("{id:guid}")]
  public async Task<ActionResult<PlaybookDto>> Update(
    Guid id, [FromBody] UpdatePlaybookRequest request, CancellationToken ct)
  {
    if (!CanWrite()) return Forbid();
    try
    {
      var dto = await _mediator.Send(new UpdatePlaybookCommand(id, ResolveProjectId(null), request, GetActorId()), ct);
      return dto is null ? NotFound(new { message = NotFoundMessage }) : Ok(dto);
    }
    catch (DomainException ex) { return Conflict(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  /// <summary>DELETE /api/playbooks/{id} — arquiva (exclusao logica).</summary>
  [HttpDelete("{id:guid}")]
  public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
  {
    if (!CanWrite()) return Forbid();
    var archived = await _mediator.Send(new DeletePlaybookCommand(id, ResolveProjectId(null), GetActorId()), ct);
    return archived ? NoContent() : NotFound(new { message = NotFoundMessage });
  }

  private bool CanWrite() => User.IsAdmin() || User.IsGlobalAdmin();

  private Guid GetActorId()
    => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g)
      ? g
      : Guid.Empty;

  private Guid? ResolveProjectId(string? requested)
    => Guid.TryParse(requested, out var asked) ? asked
      : Guid.TryParse(User.GetProjectId(), out var active) ? active : null;
}
