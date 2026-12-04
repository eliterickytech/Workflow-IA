using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Commands.Squads;
using PeopleBudget.Orchestrator.Application.Queries.Squads;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.API.Controllers.Access;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class SquadsController : ControllerBase
{
  private readonly IMediator _mediator;

  public SquadsController(IMediator mediator) { _mediator = mediator; }

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<SquadDto>>> List([FromQuery] bool? isActive = null, [FromQuery] string? projectId = null, CancellationToken ct = default)
    => Ok(await _mediator.Send(new ListSquadsQuery(isActive, projectId), ct));

  [HttpGet("{id}")]
  public async Task<ActionResult<SquadDto>> GetById(string id, CancellationToken ct)
  {
    try { return Ok(await _mediator.Send(new GetSquadByIdQuery(id), ct)); }
    catch (DomainException ex) { return NotFound(new { message = ex.Message }); }
  }

  [HttpPost]
  public async Task<ActionResult<SquadDto>> Create([FromBody] CreateSquadRequest request, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    try
    {
      var dto = await _mediator.Send(new CreateSquadCommand(request, GetActorId(), GetProjectId()), ct);
      return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }
    catch (ProjectAccessDeniedException ex) { return StatusCode(403, new { message = ex.Message }); }
    catch (DomainException ex) { return Conflict(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<SquadDto>> Update(string id, [FromBody] UpdateSquadRequest request, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    try { return Ok(await _mediator.Send(new UpdateSquadCommand(id, request, GetActorId()), ct)); }
    catch (ProjectAccessDeniedException ex) { return StatusCode(403, new { message = ex.Message }); }
    catch (DomainException ex) { return NotFound(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpDelete("{id}")]
  public async Task<IActionResult> Delete(string id, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    try
    {
      await _mediator.Send(new DeleteSquadCommand(id, GetActorId()), ct);
      return NoContent();
    }
    catch (DomainException ex) { return NotFound(new { message = ex.Message }); }
  }

  private bool IsAdmin() => User.IsAdmin();
  private Guid GetActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;
  private string? GetProjectId() => User.GetProjectId();
}
