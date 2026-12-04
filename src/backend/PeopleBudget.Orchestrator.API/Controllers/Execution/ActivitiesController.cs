using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Commands.Activities;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Activities;

namespace PeopleBudget.Orchestrator.API.Controllers.Execution;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ActivitiesController : ControllerBase
{
  private readonly IMediator _mediator;
  public ActivitiesController(IMediator mediator) => _mediator = mediator;

  /// <summary>
  /// GET /api/activities
  /// Lista atividades com filtros e paginacao.
  /// Nao-admin ve apenas as proprias (createdBy = userId).
  /// </summary>
  [HttpGet]
  public async Task<ActionResult<PagedResult<ActivityDto>>> List(
    [FromQuery] string? status,
    [FromQuery] string? search,
    [FromQuery] string? projectId,
    [FromQuery] string? subProjectId,
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 20,
    CancellationToken ct = default)
  {
    var createdBy = User.ScopeUserId();
    var result = await _mediator.Send(
      new ListActivitiesQuery(status, search, createdBy, projectId, subProjectId, page, pageSize), ct);
    return Ok(result);
  }

  /// <summary>
  /// GET /api/activities/summary
  /// KPIs (contagem por situacao) sobre TODO o conjunto que casa com os filtros,
  /// independente de paginacao. Mesmo escopo da listagem (nao-admin ve so as
  /// proprias). Ignora o filtro de status — os cards SAO o detalhamento por status.
  /// </summary>
  [HttpGet("summary")]
  public async Task<ActionResult<ActivitiesSummaryDto>> Summary(
    [FromQuery] string? search,
    [FromQuery] string? projectId,
    [FromQuery] string? subProjectId,
    CancellationToken ct = default)
  {
    var createdBy = User.ScopeUserId();
    var result = await _mediator.Send(
      new GetActivitiesSummaryQuery(search, createdBy, projectId, subProjectId), ct);
    return Ok(result);
  }

  /// <summary>
  /// POST /api/activities
  /// Cria uma nova atividade.
  /// </summary>
  [HttpPost]
  public async Task<ActionResult<ActivityDto>> Create(
    [FromBody] CreateActivityRequest request,
    CancellationToken ct)
  {
    var caller = User.GetUserId();
    if (string.IsNullOrWhiteSpace(caller) || !Guid.TryParse(caller, out var createdBy))
      return Unauthorized(new { message = "Token sem identificador de usuario valido." });

    try
    {
      var result = await _mediator.Send(new CreateActivityCommand(request, createdBy), ct);
      return CreatedAtAction(nameof(List), new { }, result);
    }
    catch (PeopleBudget.Orchestrator.Domain.Exceptions.DomainException ex)
    {
      return BadRequest(new { message = ex.Message });
    }
  }

  /// <summary>
  /// POST /api/activities/{id}/execute
  /// Executa uma atividade cadastrada via MAF.
  /// </summary>
  [HttpPost("{id}/execute")]
  public async Task<ActionResult<ExecutionDto>> Execute(
    string id,
    [FromBody] ExecuteActivityRequest? request,
    CancellationToken ct)
  {
    var userId = User.GetUserId();
    var req = (request ?? new ExecuteActivityRequest()) with { UserId = userId };
    var result = await _mediator.Send(new ExecuteActivityCommand(id, req), ct);
    return Ok(result);
  }

  /// <summary>GET /api/activities/{id} - detalhes da atividade + projeto resolvido.</summary>
  [HttpGet("{id}")]
  public async Task<ActionResult<ActivityDto>> GetById(string id, CancellationToken ct)
  {
    try
    {
      var dto = await _mediator.Send(new GetActivityByIdQuery(id), ct);
      return Ok(dto);
    }
    catch (PeopleBudget.Orchestrator.Domain.Exceptions.DomainException ex)
    {
      return NotFound(new { message = ex.Message });
    }
  }

  /// <summary>GET /api/activities/{id}/gates — lista TODOS os gates da atividade,
  /// somando todas as execucoes (a timeline agrupa por execucao no frontend).
  /// Usa o ActivityId denormalizado no gate (ListByActivityAsync).</summary>
  [HttpGet("{id}/gates")]
  public async Task<ActionResult<IReadOnlyList<ExecutionGateDto>>> ListGates(string id, CancellationToken ct)
  {
    if (!Guid.TryParse(id, out var actId)) return BadRequest(new { message = "Invalid activity id." });
    var result = await _mediator.Send(
      new PeopleBudget.Orchestrator.Application.Queries.Executions.Gates.ListGatesByActivityQuery(actId), ct);
    return Ok(result);
  }

  /// <summary>DELETE /api/activities/{id} - hard delete. Usado para limpeza
  /// de smokes/testes. Executions associadas NAO sao removidas.</summary>
  [HttpDelete("{id}")]
  public async Task<IActionResult> Delete(string id, CancellationToken ct)
  {
    try
    {
      var deleted = await _mediator.Send(
        new PeopleBudget.Orchestrator.Application.Commands.Activities.DeleteActivityCommand(id), ct);
      return deleted ? NoContent() : NotFound(new { message = "Activity nao encontrada." });
    }
    catch (PeopleBudget.Orchestrator.Domain.Exceptions.DomainException ex)
    {
      return BadRequest(new { message = ex.Message });
    }
  }

  /// <summary>PUT /api/activities/{id}/sub-projects - Architect atualiza
  /// SubProjectIds depois que IMPACTO for declarado.</summary>
  [HttpPut("{id}/sub-projects")]
  public async Task<ActionResult<ActivityDto>> UpdateSubProjects(
    string id,
    [FromBody] UpdateActivitySubProjectsRequest request,
    CancellationToken ct)
  {
    var caller = User.GetUserId();
    if (string.IsNullOrWhiteSpace(caller) || !Guid.TryParse(caller, out var updatedBy))
      return Unauthorized(new { message = "Token sem identificador de usuario valido." });
    try
    {
      var dto = await _mediator.Send(
        new PeopleBudget.Orchestrator.Application.Commands.Activities.UpdateActivitySubProjectsCommand(
          id, request.SubProjectIds ?? new List<string>(), updatedBy), ct);
      return Ok(dto);
    }
    catch (PeopleBudget.Orchestrator.Domain.Exceptions.DomainException ex)
    {
      return BadRequest(new { message = ex.Message });
    }
  }
}
