using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Web.Extensions;
using PeopleBudget.Orchestrator.Application.Commands.Roles;
using PeopleBudget.Orchestrator.Application.Queries.Roles;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.API.Controllers.Access;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class RolesController : ControllerBase
{
  private readonly IMediator _mediator;

  public RolesController(IMediator mediator) { _mediator = mediator; }

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<RoleDto>>> List([FromQuery] bool? isActive = null, [FromQuery] string? projectId = null, CancellationToken ct = default)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    return Ok(await _mediator.Send(new ListRolesQuery(isActive, projectGuid), ct));
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<RoleDto>> GetById(string id, CancellationToken ct)
  {
    try { return Ok(await _mediator.Send(new GetRoleByIdQuery(id), ct)); }
    catch (DomainException ex) { return NotFound(new { message = ex.Message }); }
  }

  [HttpPost]
  public async Task<ActionResult<RoleDto>> Create([FromBody] CreateRoleRequest request, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    try
    {
      var dto = await _mediator.Send(new CreateRoleCommand(request, GetActorId()), ct);
      return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }
    catch (DomainException ex) { return Conflict(new { message = ex.Message }); }
    catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<RoleDto>> Update(string id, [FromBody] UpdateRoleRequest request, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    try { return Ok(await _mediator.Send(new UpdateRoleCommand(id, request, GetActorId()), ct)); }
    catch (DomainException ex) { return NotFound(new { message = ex.Message }); }
  }

  [HttpDelete("{id}")]
  public async Task<IActionResult> Delete(string id, CancellationToken ct)
  {
    if (!IsAdmin()) return Forbid();
    try
    {
      await _mediator.Send(new DeleteRoleCommand(id, GetActorId()), ct);
      return NoContent();
    }
    catch (DomainException ex) { return NotFound(new { message = ex.Message }); }
  }

  private bool IsAdmin() => User.IsAdmin();
  private Guid GetActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;
}
