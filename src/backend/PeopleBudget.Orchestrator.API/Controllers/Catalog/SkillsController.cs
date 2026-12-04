using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Skills;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Skills;

namespace PeopleBudget.Orchestrator.API.Controllers.Catalog;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class SkillsController : ControllerBase
{
  private readonly IMediator _mediator;

  public SkillsController(IMediator mediator) => _mediator = mediator;

  private Guid GetActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<SkillDto>>> List([FromQuery] string? category = null, [FromQuery] string? projectId = null)
  {
    Guid? projectGuid = Guid.TryParse(projectId, out var pg) ? pg : (Guid?)null;
    var result = await _mediator.Send(new ListSkillsQuery(category, projectGuid));
    return Ok(result);
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<SkillDto>> GetById(string id)
  {
    var result = await _mediator.Send(new GetSkillByIdQuery(id));
    return Ok(result);
  }

  [HttpPost]
  public async Task<ActionResult<SkillDto>> Create([FromBody] CreateSkillRequest request)
  {
    var result = await _mediator.Send(new CreateSkillCommand(request, GetActorId()));
    return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<SkillDto>> Update(string id, [FromBody] UpdateSkillRequest request)
  {
    var result = await _mediator.Send(new UpdateSkillCommand(id, request));
    return Ok(result);
  }

  [HttpDelete("{id}")]
  public async Task<ActionResult<SkillDto>> Deactivate(string id)
  {
    var result = await _mediator.Send(new DeactivateSkillCommand(id));
    return Ok(result);
  }
}
