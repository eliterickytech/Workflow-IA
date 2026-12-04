using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Commands.Technologies;
using PeopleBudget.Orchestrator.Application.Queries.Technologies;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class TechnologiesController : ControllerBase
{
  private readonly IMediator _mediator;

  public TechnologiesController(IMediator mediator) { _mediator = mediator; }

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<TechnologyDto>>> List([FromQuery] bool? isActive = null, [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    return Ok(await _mediator.Send(new ListTechnologiesQuery(isActive, projectGuid), ct));
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<TechnologyDto>> GetById(string id, CancellationToken ct)
  {
    try { return Ok(await _mediator.Send(new GetTechnologyByIdQuery(id), ct)); }
    catch (DomainException ex) { return NotFound(new { message = ex.Message }); }
  }

  [HttpPost]
  public async Task<ActionResult<TechnologyDto>> Create([FromBody] CreateTechnologyRequest request, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    try
    {
      var dto = await _mediator.Send(new CreateTechnologyCommand(request, GetActorId()), ct);
      return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }
    catch (DomainException ex) { return Conflict(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<TechnologyDto>> Update(string id, [FromBody] UpdateTechnologyRequest request, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    try { return Ok(await _mediator.Send(new UpdateTechnologyCommand(id, request, GetActorId()), ct)); }
    catch (DomainException ex) { return NotFound(new { message = ex.Message }); }
  }

  [HttpDelete("{id}")]
  public async Task<IActionResult> Delete(string id, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    try
    {
      await _mediator.Send(new DeleteTechnologyCommand(id, GetActorId()), ct);
      return NoContent();
    }
    catch (DomainException ex) { return NotFound(new { message = ex.Message }); }
  }

  private bool IsAdmin() => User.IsAdmin();
  private Guid GetActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;
}
