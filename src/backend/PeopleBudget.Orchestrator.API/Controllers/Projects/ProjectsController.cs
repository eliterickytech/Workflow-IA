using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleBudget.Orchestrator.Application.Commands.Projects;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Application.Queries.Projects;

namespace PeopleBudget.Orchestrator.API.Controllers.Projects;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ProjectsController : ControllerBase
{
  private readonly IMediator _mediator;

  public ProjectsController(IMediator mediator) => _mediator = mediator;

  private Guid GetActorId() => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var g) ? g : Guid.Empty;

  [HttpGet]
  public async Task<ActionResult<IReadOnlyList<ProjectDto>>> List()
  {
    var result = await _mediator.Send(new ListProjectsQuery());
    return Ok(result);
  }

  [HttpGet("{id}")]
  public async Task<ActionResult<ProjectDto>> GetById(string id)
  {
    var result = await _mediator.Send(new GetProjectByIdQuery(id));
    return Ok(result);
  }

  [HttpPost]
  public async Task<ActionResult<ProjectDto>> Create([FromBody] CreateProjectRequest request)
  {
    var result = await _mediator.Send(new CreateProjectCommand(request, GetActorId()));
    return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
  }

  [HttpPut("{id}")]
  public async Task<ActionResult<ProjectDto>> Update(string id, [FromBody] UpdateProjectRequest request)
  {
    var result = await _mediator.Send(new UpdateProjectCommand(id, request, GetActorId()));
    return Ok(result);
  }

  [HttpDelete("{id}")]
  public async Task<ActionResult<ProjectDto>> Deactivate(string id)
  {
    var result = await _mediator.Send(new DeactivateProjectCommand(id));
    return Ok(result);
  }
}
